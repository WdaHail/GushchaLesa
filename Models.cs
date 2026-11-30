namespace GushchaLesa;

public class UserRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "User";
}

public class Service
{
    public int Id
    {
        get; set;
    }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Price
    {
        get; set;
    }
    public bool Extra
    {
        get; set;
    }
    public bool Active { get; set; } = true;
    public int Capacity { get; set; } = 6;
    public string Image { get; set; } = "cabin.jpg";
}

public class Booking
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
    public string UserId { get; set; } = "";
    public int ServiceId
    {
        get; set;
    }
    public string ServiceName { get; set; } = "";
    public DateTime Start
    {
        get; set;
    }
    public DateTime End
    {
        get; set;
    }
    public int Guests
    {
        get; set;
    }
    public List<int> ExtraIds { get; set; } = [];
    public string Extras { get; set; } = "";
    public decimal Total
    {
        get; set;
    }
    public string Status { get; set; } = "Ожидает подтверждения";
    public DateTime Created { get; set; } = DateTime.UtcNow;
}

public class Review
{
    public int Id
    {
        get; set;
    }
    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Text { get; set; } = "";
    public int Rating { get; set; } = 5;
    public bool Approved
    {
        get; set;
    }
    public DateTime Created { get; set; } = DateTime.UtcNow;
}

public class Message
{
    public int Id
    {
        get; set;
    }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Text { get; set; } = "";
    public bool Handled
    {
        get; set;
    }
}

public class Settings
{
    public string Name { get; set; } = "Гуща леса";
    public string Tagline { get; set; } = "Отдых в гармонии с природой";
    public string About { get; set; } = "Гуща леса — база отдыха для семей и компаний. На сайте можно выбрать домик или беседку, заказать баню и оставить заявку на бронирование.";
    public string Rules { get; set; } = "Тишина с 22:00 до 08:00. Курение только в отведённых местах. Костры — только в оборудованных зонах. Проживание с питомцами по согласованию. Отмена заявки доступна до начала отдыха.";
    public string Phone { get; set; } = "+7 (000) 000-00-00";
    public string Email { get; set; } = "hello@example.com";
    public string Address { get; set; } = "Адрес базы уточняется. Замените данные в панели администратора.";
    public string MapLat { get; set; } = "53.20";
    public string MapLon { get; set; } = "50.10";
    public string SocialUrl { get; set; } = "";
}

public class State
{
    public List<UserRecord> Users { get; set; } = [];
    public List<Service> Services { get; set; } = [];
    public List<Booking> Bookings { get; set; } = [];
    public List<Review> Reviews { get; set; } = [];
    public List<Message> Messages { get; set; } = [];
    public Settings Settings { get; set; } = new();
}
