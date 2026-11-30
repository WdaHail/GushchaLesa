using System.Globalization;
using System.Net.Mail;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GushchaLesa.Controllers;

public class SiteController(Store db) : Controller
{
    string Uid => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    IActionResult Page(string name)
    {
        ViewData["Page"] = name;
        return View(name, db.Read(s => s));
    }

    IActionResult Done(string message, string url)
    {
        TempData["Notice"] = message;
        return LocalRedirect(url);
    }

    IActionResult Fail(string message, string url)
    {
        TempData["Error"] = message;
        return LocalRedirect(url);
    }

    static string Clean(string? value, int max = 200) => (value ?? "").Trim()[..Math.Min((value ?? "").Trim().Length, max)];
    static bool EmailOk(string email) => MailAddress.TryCreate(email, out var address) && address.Address == email && email.Length <= 254;
    static bool PhoneOk(string phone) => phone.Count(char.IsDigit) is >= 10 and <= 15;
    public IActionResult Index() => Page("Index");
    public IActionResult About() => Page("About");
    public IActionResult Services() => Page("Services");
    public IActionResult Booking() => Page("Booking");
    public IActionResult Reviews() => Page("Reviews");
    public IActionResult Contacts() => Page("Contacts");
    public IActionResult Login() => Page("Login");
    public IActionResult Privacy() => Page("Privacy");
    [Authorize]
    public IActionResult Account() => Page("Account");
    [Authorize(Roles = "Admin,Manager")]
    public IActionResult Admin() => Page("Admin");
    [Route("denied")]
    public IActionResult Denied()
    {
        Response.StatusCode = 403;
        return Page("Denied");
    }

    [Route("error")]
    public IActionResult Error()
    {
        Response.StatusCode = 500;
        return Page("Error");
    }

    [HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> SignIn(string email, string password)
    {
        var user = db.Read(s => s.Users.FirstOrDefault(u => u.Email == Clean(email).ToLowerInvariant()));
        if (user == null
            || string.IsNullOrEmpty(password)
            || password.Length > 256
            || new PasswordHasher<UserRecord>().VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
            return Fail("Неверная почта или пароль.", "/login");
        await Authenticate(user);
        return Redirect(user.Role == "User" ? "/account" : "/admin");
    }

    async Task Authenticate(UserRecord u) =>
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, u.Id),
                        new Claim(ClaimTypes.Name, u.Name),
                        new Claim(ClaimTypes.Role, u.Role)
                    },
                    CookieAuthenticationDefaults.AuthenticationScheme)));

    [HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> Register(string name, string email, string phone, string password, bool consent)
    {
        email = Clean(email, 254).ToLowerInvariant();
        name = Clean(name, 80);
        phone = Clean(phone, 30);
        if (!consent || name.Length < 2 || !EmailOk(email) || !PhoneOk(phone) || password is null || password.Length is < 12 or > 128)
            return Fail("Укажите имя, корректные почту и телефон, пароль от 12 до 128 символов и согласие на обработку данных.", "/login");
        var u = new UserRecord
        {
            Name = name,
            Email = email,
            Phone = phone
        };
        u.PasswordHash = new PasswordHasher<UserRecord>().HashPassword(u, password);
        var saved = db.Write(s =>
        {
            if (s.Users.Any(x => x.Email == email))
                return false;
            s.Users.Add(u);
            return true;
        });
        if (!saved)
            return Fail("Этот адрес уже зарегистрирован.", "/login");
        await Authenticate(u);
        return Done("Добро пожаловать! Теперь вы можете бронировать отдых.", "/account");
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return Redirect("/");
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Profile(string name, string phone, string? currentPassword, string? newPassword)
    {
        name = Clean(name, 80);
        phone = Clean(phone, 30);
        if (name.Length < 2 || !PhoneOk(phone))
            return Fail("Проверьте имя и телефон.", "/account");
        var u = db.Read(s => s.Users.Single(x => x.Id == Uid));
        if (!string.IsNullOrEmpty(newPassword))
        {
            if (newPassword.Length is < 12 or > 128
                || string.IsNullOrEmpty(currentPassword)
                || currentPassword.Length > 256
                || new PasswordHasher<UserRecord>().VerifyHashedPassword(u, u.PasswordHash, currentPassword) == PasswordVerificationResult.Failed)
                return Fail("Проверьте текущий пароль. Новый должен содержать от 12 до 128 символов.", "/account");
            u.PasswordHash = new PasswordHasher<UserRecord>().HashPassword(u, newPassword);
        }

        u.Name = name;
        u.Phone = phone;
        db.Write(s =>
        {
            var old = s.Users.Single(x => x.Id == Uid);
            old.Name = name;
            old.Phone = phone;
            old.PasswordHash = u.PasswordHash;
            return true;
        });
        await Authenticate(u);
        return Done("Профиль сохранён.", "/account");
    }

    [HttpGet]
    public IActionResult Availability(int serviceId, string? date)
    {
        if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            return BadRequest();
        return Json(db.Read(s => s.Bookings.Where(b => b.Status != "Отменено"
            && (b.ServiceId == serviceId
            || b.ExtraIds.Contains(serviceId))
            && b.Start < day.AddDays(1)
            && b.End > day).Select(b => new { start = b.Start.ToString("HH:mm"), end = b.End.ToString("HH:mm") })));
    }

    [HttpPost, Authorize]
    public IActionResult CreateBooking(int serviceId, string date, int hour, int duration, int guests, int[] extras, bool consent)
    {
        if (!consent
            || !DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || hour < 8
            || hour > 21
            || duration < 1
            || duration > 12
            || hour + duration > 22
            || guests < 1)
            return Fail("Проверьте дату, время, число гостей и согласие. Бронирование доступно с 08:00 до 22:00.", "/booking");
        var start = day.AddHours(hour);
        var end = start.AddHours(duration);
        if (start < Store.Now || start > Store.Now.AddYears(1))
            return Fail("Выберите будущее время в пределах одного года.", "/booking");
        var result = db.Write(s =>
        {
            var main = s.Services.FirstOrDefault(x => x.Id == serviceId && !x.Extra && x.Active);
            if (main == null || guests > main.Capacity)
                return "Услуга недоступна или превышена вместимость.";
            var ids = (extras ?? []).Distinct().ToList();
            var selected = s.Services.Where(x => ids.Contains(x.Id) && x.Extra && x.Active).ToList();
            if (selected.Count != ids.Count)
                return "Одна из дополнительных услуг недоступна.";
            if (selected.Any(x => x.Id == 4 && guests > x.Capacity))
                return "Вместимость бани — 6 гостей. Для большей группы свяжитесь с администратором.";
            if (Store.Conflict(s, main.Id, start, end) || selected.Any(x => x.Id == 4 && Store.Conflict(s, x.Id, start, end)))
                return "Это время уже занято. Выберите другой интервал.";
            var total = main.Price * duration + selected.Sum(x => x.Price * (x.Id == 4 ? duration : x.Id == 6 ? guests : 1));
            var b = new Booking
            {
                UserId = Uid,
                ServiceId = main.Id,
                ServiceName = main.Name,
                Start = start,
                End = end,
                Guests = guests,
                ExtraIds = ids,
                Extras = string.Join(", ", selected.Select(x => x.Name)),
                Total = total
            };
            s.Bookings.Add(b);
            return "OK";
        });
        return result == "OK" ? Done("Заявка отправлена. Статус и уведомления появятся в личном кабинете.", "/account") : Fail(result, "/booking");
    }

    [HttpPost, Authorize]
    public IActionResult CancelBooking(string id)
    {
        var ok = db.Write(s =>
        {
            var b = s.Bookings.FirstOrDefault(x => x.Id == id && x.UserId == Uid);
            if (b == null || b.Start <= Store.Now || b.Status == "Отменено")
                return false;
            b.Status = "Отменено";
            return true;
        });
        return ok ? Done("Бронирование отменено.", "/account") : Fail("Это бронирование нельзя отменить.", "/account");
    }

    [HttpPost, Authorize]
    public IActionResult AddReview(int rating, string text)
    {
        text = Clean(text, 2000);
        if (rating < 1 || rating > 5 || text.Length < 10)
            return Fail("Выберите оценку и напишите отзыв от 10 до 2000 символов.", "/reviews");
        var ok = db.Write(s =>
        {
            if (!s.Bookings.Any(b => b.UserId == Uid
                && b.Status == "Подтверждено"
                && b.End < Store.Now)
                || s.Reviews.Any(r => r.UserId == Uid))
                return false;
            s.Reviews.Add(new Review
            {
                Id = s.Reviews.Select(r => r.Id).DefaultIfEmpty().Max() + 1,
                UserId = Uid,
                Name = s.Users.Single(x => x.Id == Uid).Name,
                Text = text,
                Rating = rating
            });
            return true;
        });
        return ok ? Done("Спасибо! Отзыв отправлен на модерацию.", "/reviews") : Fail("Оставить один отзыв можно после подтверждённого посещения базы.", "/reviews");
    }

    [HttpPost, EnableRateLimiting("login")]
    public IActionResult Contact(string name, string email, string text, bool consent)
    {
        name = Clean(name, 80);
        email = Clean(email, 254);
        text = Clean(text, 3000);
        if (!consent || name.Length < 2 || !EmailOk(email) || text.Length < 10)
            return Fail("Заполните имя, почту, сообщение от 10 символов и согласие.", "/contacts");
        db.Write(s =>
        {
            s.Messages.Add(new Message
            {
                Id = s.Messages.Select(m => m.Id).DefaultIfEmpty().Max() + 1,
                Name = name,
                Email = email,
                Text = text
            });
            return true;
        });
        return Done("Сообщение сохранено. Администратор увидит его в панели управления.", "/contacts");
    }

    [HttpPost, Authorize(Roles = "Admin,Manager")]
    public IActionResult BookingStatus(string id, string status)
    {
        if (status is not ("Подтверждено" or "Отменено"))
            return BadRequest();
        var ok = db.Write(s =>
        {
            var b = s.Bookings.FirstOrDefault(x => x.Id == id);
            if (b == null)
                return false;
            if (status == "Подтверждено"
                && (b.Start < Store.Now
                || Store.Conflict(s, b.ServiceId, b.Start, b.End, b.Id)
                || b.ExtraIds.Contains(4)
                && Store.Conflict(s, 4, b.Start, b.End, b.Id)))
                return false;
            b.Status = status;
            return true;
        });
        return ok ? Done("Статус обновлён.", "/admin#bookings") : Fail("Заявка не найдена, время прошло или интервал занят.", "/admin#bookings");
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public IActionResult SaveService(int id, string name, string description, decimal price, int capacity, bool extra, bool active)
    {
        name = Clean(name, 100);
        description = Clean(description, 1000);
        if (name.Length < 3 || description.Length < 10 || price < 0 || price > 1000000 || capacity < 1 || capacity > 200)
            return Fail("Проверьте данные услуги.", "/admin#services");
        db.Write(s =>
        {
            var item = s.Services.FirstOrDefault(x => x.Id == id);
            if (item == null)
            {
                item = new Service
                {
                    Id = s.Services.Select(x => x.Id).DefaultIfEmpty().Max() + 1
                };
                s.Services.Add(item);
                item.Extra = extra;
            }

            item.Name = name;
            item.Description = description;
            item.Price = price;
            item.Capacity = capacity;
            item.Active = active;
            return true;
        });
        return Done("Услуга сохранена.", "/admin#services");
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public IActionResult DeleteService(int id)
    {
        db.Write(s =>
        {
            var item = s.Services.FirstOrDefault(x => x.Id == id);
            if (item != null)
            {
                if (s.Bookings.Any(b => b.ServiceId == id || b.ExtraIds.Contains(id)))
                    item.Active = false;
                else
                    s.Services.Remove(item);
            }

            return true;
        });
        return Done("Услуга удалена из каталога. Для услуг с историей сохраняется архивная запись.", "/admin#services");
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public IActionResult Moderate(int id, string action)
    {
        db.Write(s =>
        {
            var r = s.Reviews.FirstOrDefault(x => x.Id == id);
            if (r != null)
            {
                if (action == "approve")
                    r.Approved = true;
                else if (action == "hide")
                    r.Approved = false;
                else if (action == "delete")
                    s.Reviews.Remove(r);
            }

            return true;
        });
        return Done("Модерация выполнена.", "/admin#reviews");
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public IActionResult SetRole(string id, string role)
    {
        if (role is not ("User" or "Manager" or "Admin"))
            return BadRequest();
        var ok = db.Write(s =>
        {
            var u = s.Users.FirstOrDefault(x => x.Id == id);
            if (u == null || u.Id == Uid || (u.Role == "Admin" && role != "Admin" && s.Users.Count(x => x.Role == "Admin") == 1))
                return false;
            u.Role = role;
            return true;
        });
        return ok ? Done("Роль обновлена.", "/admin#users") : Fail("Нельзя изменить собственную роль или удалить последнего администратора.", "/admin#users");
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public IActionResult SaveSettings(string name, string tagline, string about, string rules, string phone, string email, string address, string mapLat, string mapLon, string socialUrl)
    {
        if (Clean(name).Length < 2
            || !PhoneOk(phone ?? "")
            || !EmailOk(Clean(email))
            || !double.TryParse(mapLat, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
            || lat is < -85 or > 85
            || !double.TryParse(mapLon, NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)
            || lon is < -180 or > 180)
            return Fail("Проверьте название, телефон, почту и координаты (через точку).", "/admin#settings");
        if (!string.IsNullOrWhiteSpace(socialUrl) && (!Uri.TryCreate(socialUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https"))
            return Fail("Ссылка на соцсеть должна начинаться с https://.", "/admin#settings");
        db.Write(s =>
        {
            s.Settings = new Settings
            {
                Name = Clean(name, 100),
                Tagline = Clean(tagline),
                About = Clean(about, 5000),
                Rules = Clean(rules, 3000),
                Phone = Clean(phone, 30),
                Email = Clean(email, 254),
                Address = Clean(address, 500),
                MapLat = lat.ToString(CultureInfo.InvariantCulture),
                MapLon = lon.ToString(CultureInfo.InvariantCulture),
                SocialUrl = Clean(socialUrl, 500)
            };
            return true;
        });
        return Done("Настройки и контент сохранены.", "/admin#settings");
    }

    [HttpPost, Authorize(Roles = "Admin,Manager")]
    public IActionResult HandleMessage(int id)
    {
        db.Write(s =>
        {
            var m = s.Messages.FirstOrDefault(x => x.Id == id);
            if (m != null)
                m.Handled = true;
            return true;
        });
        return Done("Обращение обработано.", "/admin#messages");
    }
}

