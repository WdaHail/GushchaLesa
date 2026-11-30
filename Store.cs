using System.Text.Json;
using Microsoft.AspNetCore.Identity;

namespace GushchaLesa;

public sealed class Store
{
    readonly object gate = new();
    readonly string path;
    State state;
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true
    };
    public Store(IWebHostEnvironment env)
    {
        var folder = GetDataDirectory(env);
        Directory.CreateDirectory(folder);
        path = Path.Combine(folder, "site.json");
        if (File.Exists(path))
        {
            state = JsonSerializer.Deserialize<State>(File.ReadAllText(path)) ?? throw new InvalidDataException("Некорректный файл данных");
            bool changed = false;
            if (state.Settings.Name == "Лесной берег")
            {
                state.Settings.Name = "Гуща леса";
                changed = true;
            }

            if (state.Settings.Tagline == "Отдых на природе")
            {
                state.Settings.Tagline = "Место, где можно выдохнуть";
                changed = true;
            }

            foreach (var service in state.Services.Where(x => x.Image == "cabin.jpg" && (x.Id == 1 || x.Id == 3)))
            {
                service.Image = service.Id == 1 ? "forest-house.jpg" : "family-house.jpg";
                changed = true;
            }

            if (changed)
                Save(state);
            return;
        }

        var password = Environment.GetEnvironmentVariable("RESORT_ADMIN_PASSWORD");
        if (string.IsNullOrEmpty(password))
        {
            password = "Lb!" + Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(12));
            File.WriteAllText(Path.Combine(folder, "first-login.txt"), $"Email: admin@example.com\nPassword: {password}\nСмените пароль в личном кабинете и удалите этот файл.");
        }

        if (password.Length < 12)
            throw new InvalidOperationException("RESORT_ADMIN_PASSWORD должен содержать не менее 12 символов.");
        var admin = new UserRecord

        {
            Name = "Администратор",
            Email = "admin@example.com",
            Role = "Admin"
        };
        admin.PasswordHash = new PasswordHasher<UserRecord>().HashPassword(admin, password);
        state = new State

        {
            Users = [admin],
            Services = [new()

            {
                Id = 1,
                Name = "Домик среди сосен",
                Description = "Тёплый деревянный дом с террасой, кухней и видом на лес. Для семейных выходных и неспешных вечеров.",
                Price = 1200,
                Capacity = 6,
                Image = "forest-house.jpg"
            }, new()

            {
                Id = 2,
                Name = "Беседка у воды",
                Description = "Просторная крытая беседка с большим столом и оборудованной зоной барбекю.",
                Price = 600,
                Capacity = 12,
                Image = "lake.jpg"
            }, new()

            {
                Id = 3,
                Name = "Большой семейный дом",
                Description = "Место для компании: две спальни, общая гостиная и собственная терраса.",
                Price = 1800,
                Capacity = 10,
                Image = "family-house.jpg"
            }, new()

            {
                Id = 4,
                Name = "Баня на дровах",
                Description = "Парная с берёзовыми вениками. Доплата за каждый час бронирования.",
                Price = 1500,
                Extra = true,
                Image = "sauna.jpg",
                Capacity = 6
            }, new()

            {
                Id = 5,
                Name = "Аренда инвентаря",
                Description = "Набор для активного отдыха на всё время бронирования.",
                Price = 700,
                Extra = true,
                Image = "lake.jpg"
            }, new()

            {
                Id = 6,
                Name = "Питание",
                Description = "Обед на каждого гостя, один раз за бронирование.",
                Price = 850,
                Extra = true,
                Image = "cabin.jpg"
            }

            ]
        };
        Save(state);
    }

    public T Read<T>(Func<State, T> read)
    {
        lock (gate)
        {
            return read(Clone(state));
        }
    }

    public T Write<T>(Func<State, T> write)
    {
        lock (gate)
        {
            var next = Clone(state);
            var result = write(next);
            Save(next);
            state = next;
            return result;
        }
    }

    static State Clone(State s) => JsonSerializer.Deserialize<State>(JsonSerializer.Serialize(s))!;
    void Save(State s)
    {
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(s, Json));
        File.Move(path + ".tmp", path, true);
    }

    public static DateTime Now => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Europe/Samara");

    // Локально используется App_Data; на хостинге путь задаётся в web.config.
    public static string GetDataDirectory(IWebHostEnvironment environment)
    {
        var configured = Environment.GetEnvironmentVariable("RESORT_DATA_DIRECTORY");
        var relativePath = string.IsNullOrWhiteSpace(configured) ? "App_Data" : configured;
        return Path.GetFullPath(Path.Combine(environment.ContentRootPath, relativePath));
    }

    public static bool Conflict(State s, int service, DateTime start, DateTime end, string? except = null) => s.Bookings.Any(b => b.Id != except
        && b.Status != "Отменено"
        && b.Start < end
        && b.End > start
        && (b.ServiceId == service
        || b.ExtraIds.Contains(service)));
}
