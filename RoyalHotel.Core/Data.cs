using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Net.Mail;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace RoyalHotel.Core;


public class Account
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "Client";
}

public class RoomType
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Image { get; set; } = "";
    public decimal Price { get; set; }
}

public class Room
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public int RoomTypeId { get; set; }
    public bool Active { get; set; } = true;
}

public class Booking
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public int RoomId { get; set; }
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public decimal Total { get; set; }
    public string Status { get; set; } = "Confirmed";
}

public class Payment
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public decimal Amount { get; set; }
    public string Method { get; set; } = "Cash";
    public DateTime Date { get; set; } = DateTime.Today;
}



public class HotelDb : DbContext
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnConfiguring(
        DbContextOptionsBuilder b)
    {
        b.UseSqlite(
            "Data Source=" +
            (Environment.GetEnvironmentVariable("HOTEL_DB")
            ?? Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.UserProfile),
                "royalhotel.db"))
        );
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Account>()
            .HasIndex(x => x.Email)
            .IsUnique();

        b.Entity<Room>()
            .HasOne<RoomType>()
            .WithMany()
            .HasForeignKey(x => x.RoomTypeId);

        b.Entity<Booking>()
            .HasOne<Account>()
            .WithMany()
            .HasForeignKey(x => x.AccountId);

        b.Entity<Booking>()
            .HasOne<Room>()
            .WithMany()
            .HasForeignKey(x => x.RoomId);

        b.Entity<Payment>()
            .HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId);
    }

    // ==================== INITIALISATION ====================

    public static void Init()
    {
        using var d = new HotelDb();

        d.Database.EnsureCreated();

        if (!d.Accounts.Any(x => x.Role == "Admin"))
        {
            var pw = Environment.GetEnvironmentVariable(
                "HOTEL_ADMIN_PASSWORD");

            if (!string.IsNullOrWhiteSpace(pw))
            {
                d.Accounts.Add(new Account
                {
                    Name = "Direction",
                    Email = "admin@royal.local",
                    Role = "Admin",
                    PasswordHash = Hotel.Hash(pw)
                });
            }
        }

        AddRoomType(d,
            "Deluxe Room",
            1200,
            "https://images.unsplash.com/photo-1566665797739-1674de7a421a?auto=format&fit=crop&w=1400&q=85");

        AddRoomType(d,
            "Superior Room",
            1800,
            "https://images.unsplash.com/photo-1611892440504-42a792e24d32?auto=format&fit=crop&w=1400&q=85");

        AddRoomType(d,
            "Junior Suite",
            2500,
            "https://images.unsplash.com/photo-1590490360182-c33d57733427?auto=format&fit=crop&w=1400&q=85");

        AddRoomType(d,
            "Executive Suite",
            3500,
            "https://images.unsplash.com/photo-1618773928121-c32242e63f39?auto=format&fit=crop&w=1400&q=85");

        AddRoomType(d,
            "Presidential Suite",
            6500,
            "https://images.unsplash.com/photo-1582719478250-2e9b9a0e4b1a?auto=format&fit=crop&w=1400&q=85");

        AddRoomType(d,
            "Private Riad",
            8000,
            "https://images.unsplash.com/photo-1542314831-068cd1dbfeeb?auto=format&fit=crop&w=1400&q=85");

        AddRoomType(d,
            "Royal Villa",
            12000,
            "https://images.unsplash.com/photo-1613490493576-7fde63acd811?auto=format&fit=crop&w=1400&q=85");

        AddRoomType(d,
            "Imperial Residence",
            18000,
            "https://images.unsplash.com/photo-1600607687939-ce8a6c25118c?auto=format&fit=crop&w=1400&q=85");

        d.SaveChanges();
    }

    private static void AddRoomType(
        HotelDb d,
        string name,
        decimal price,
        string image)
    {
        if (d.RoomTypes.Any(x => x.Name == name))
            return;

        var t = new RoomType
        {
            Name = name,
            Description =
                "Un séjour exceptionnel, entre confort et élégance.",
            Price = price,
            Image = image
        };

        d.RoomTypes.Add(t);
        d.SaveChanges();

        for (int k = 1; k <= 3; k++)
        {
            d.Rooms.Add(new Room
            {
                Number = $"{t.Id:00}{k:00}",
                RoomTypeId = t.Id
            });
        }

        d.SaveChanges();
    }
}

// ==================== SERVICES METIER ====================

public static class Hotel
{
    // ==================== SECURITE ====================

    public static string Hash(string p)
    {
        var s = RandomNumberGenerator.GetBytes(16);

        return Convert.ToBase64String(s) + ":" +
            Convert.ToBase64String(
                Rfc2898DeriveBytes.Pbkdf2(
                    p,
                    s,
                    210000,
                    HashAlgorithmName.SHA256,
                    32));
    }

    public static bool Verify(string p, string h)
    {
        try
        {
            var a = h.Split(':');

            return CryptographicOperations.FixedTimeEquals(
                Convert.FromBase64String(a[1]),
                Rfc2898DeriveBytes.Pbkdf2(
                    p,
                    Convert.FromBase64String(a[0]),
                    210000,
                    HashAlgorithmName.SHA256,
                    32));
        }
        catch
        {
            return false;
        }
    }

    // ==================== JOURNALISATION ====================

    public static void Log(string s)
    {
        File.AppendAllText(
            Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.UserProfile),
                "royalhotel.log"),
            DateTime.UtcNow + " " + s + Environment.NewLine);
    }

    // ==================== DISPONIBILITE ====================

    public static bool IsAvailable(
        int room,
        DateTime start,
        DateTime end,
        int excludedBookingId = 0)
    {
        using var d = new HotelDb();

        start = start.Date;
        end = end.Date;

        if (start < DateTime.Today || end <= start)
            return false;

        if (!d.Rooms.Any(x => x.Id == room && x.Active))
            return false;

        return !d.Bookings.Any(x =>
            x.RoomId == room &&
            x.Id != excludedBookingId &&
            x.Status != "Cancelled" &&
            x.Start < end &&
            x.End > start);
    }

    // ==================== RESERVATION ====================

    public static Booking Reserve(
        int account,
        int room,
        DateTime start,
        DateTime end)
    {
        using var d = new HotelDb();
        using var tx = d.Database.BeginTransaction();

        start = start.Date;
        end = end.Date;

        if (start < DateTime.Today || end <= start)
            throw new Exception("Dates invalides.");

        if (!d.Accounts.Any(x => x.Id == account))
            throw new Exception("Client introuvable.");

        var r = d.Rooms.SingleOrDefault(
            x => x.Id == room && x.Active);

        if (r == null)
            throw new Exception("Chambre inexistante ou inactive.");

        if (d.Bookings.Any(x =>
            x.RoomId == room &&
            x.Status != "Cancelled" &&
            x.Start < end &&
            x.End > start))
        {
            throw new Exception("Chambre indisponible.");
        }

        var type = d.RoomTypes.Find(r.RoomTypeId);

        if (type == null || type.Price <= 0)
            throw new Exception("Tarif de chambre invalide.");

        var b = new Booking
        {
            AccountId = account,
            RoomId = room,
            Start = start,
            End = end,
            Total = type.Price * (end - start).Days,
            Status = "Confirmed"
        };

        d.Bookings.Add(b);
        d.SaveChanges();

        tx.Commit();

        Log("Booking " + b.Id);

        return b;
    }

    // ==================== ANNULATION ====================

    public static void CancelBooking(int bookingId, int accountId)
    {
        using var d = new HotelDb();

        var b = d.Bookings.SingleOrDefault(x =>
            x.Id == bookingId &&
            x.AccountId == accountId);

        if (b == null)
            throw new Exception("Réservation introuvable.");

        if (b.Status != "Confirmed")
            throw new Exception("Réservation non annulable.");

        if (b.Start.Date <= DateTime.Today)
            throw new Exception("Le séjour a déjà commencé ou commence aujourd'hui.");

        b.Status = "Cancelled";

        d.SaveChanges();

        Log("Annulation réservation RH-" + b.Id);
    }

    // ==================== MODIFICATION RESERVATION ====================

    public static void UpdateBooking(
        int bookingId,
        int roomId,
        DateTime start,
        DateTime end)
    {
        using var d = new HotelDb();
        using var tx = d.Database.BeginTransaction();

        var b = d.Bookings.Find(bookingId);

        if (b == null)
            throw new Exception("Réservation introuvable.");

        if (b.Status != "Confirmed")
            throw new Exception("Réservation non modifiable.");

        if (b.Start.Date <= DateTime.Today)
            throw new Exception("Le séjour a déjà commencé ou commence aujourd'hui.");

        start = start.Date;
        end = end.Date;

        if (start < DateTime.Today || end <= start)
            throw new Exception("Dates invalides.");

        var room = d.Rooms.SingleOrDefault(
            x => x.Id == roomId && x.Active);

        if (room == null)
            throw new Exception("Chambre introuvable ou inactive.");

        bool conflict = d.Bookings.Any(x =>
            x.Id != bookingId &&
            x.RoomId == roomId &&
            x.Status != "Cancelled" &&
            x.Start < end &&
            x.End > start);

        if (conflict)
            throw new Exception("Chambre indisponible.");

        var type = d.RoomTypes.Find(room.RoomTypeId);

        if (type == null || type.Price <= 0)
            throw new Exception("Tarif invalide.");

        decimal total = type.Price * (end - start).Days;

        decimal paid = d.Payments
            .Where(x => x.BookingId == bookingId)
            .AsEnumerable()
            .Sum(x => x.Amount);

        if (paid > total)
            throw new Exception(
                "Le nouveau montant est inférieur au montant déjà payé.");

        b.RoomId = roomId;
        b.Start = start;
        b.End = end;
        b.Total = total;

        d.SaveChanges();
        tx.Commit();

        Log("Modification réservation RH-" + bookingId);
    }

    // ==================== PAIEMENTS ====================

    public static decimal GetPaidAmount(int bookingId)
    {
        using var d = new HotelDb();

        return d.Payments
            .Where(x => x.BookingId == bookingId)
            .AsEnumerable()
            .Sum(x => x.Amount);
    }

    public static decimal GetRemainingAmount(int bookingId)
    {
        using var d = new HotelDb();

        var b = d.Bookings.Find(bookingId);

        if (b == null)
            throw new Exception("Réservation introuvable.");

        return Math.Max(
            0,
            b.Total - GetPaidAmount(bookingId));
    }

    public static Payment AddPayment(
        int bookingId,
        decimal amount,
        string method)
    {
        using var d = new HotelDb();
        using var tx = d.Database.BeginTransaction();

        var b = d.Bookings.Find(bookingId);

        if (b == null)
            throw new Exception("Réservation introuvable.");

        if (b.Status == "Cancelled")
            throw new Exception("Réservation annulée.");

        if (amount <= 0)
            throw new Exception("Montant invalide.");

        if (string.IsNullOrWhiteSpace(method))
            throw new Exception("Mode de paiement obligatoire.");

        decimal paid = d.Payments
            .Where(x => x.BookingId == bookingId)
            .AsEnumerable()
            .Sum(x => x.Amount);

        if (amount > b.Total - paid)
            throw new Exception("Le montant dépasse le reste à payer.");

        var payment = new Payment
        {
            BookingId = bookingId,
            Amount = amount,
            Method = method.Trim(),
            Date = DateTime.Today
        };

        d.Payments.Add(payment);
        d.SaveChanges();
        tx.Commit();

        Log("Paiement réservation RH-" + bookingId);

        return payment;
    }

    // ==================== DASHBOARD ====================

    public static int TotalClients()
    {
        using var d = new HotelDb();

        return d.Accounts.Count(x => x.Role == "Client");
    }

    public static int TotalRooms()
    {
        using var d = new HotelDb();

        return d.Rooms.Count();
    }

    public static int TotalBookings()
    {
        using var d = new HotelDb();

        return d.Bookings.Count();
    }

    public static int ConfirmedBookings()
    {
        using var d = new HotelDb();

        return d.Bookings.Count(
            x => x.Status == "Confirmed");
    }

    public static int CancelledBookings()
    {
        using var d = new HotelDb();

        return d.Bookings.Count(
            x => x.Status == "Cancelled");
    }

    public static int OccupiedRooms()
    {
        using var d = new HotelDb();

        var today = DateTime.Today;

        return d.Bookings
            .Where(x =>
                x.Status != "Cancelled" &&
                x.Start <= today &&
                x.End > today &&
                d.Rooms.Any(r =>
                    r.Id == x.RoomId && r.Active))
            .Select(x => x.RoomId)
            .Distinct()
            .Count();
    }

    public static int AvailableRooms()
    {
        using var d = new HotelDb();

        int active = d.Rooms.Count(x => x.Active);

        return Math.Max(0, active - OccupiedRooms());
    }

    public static double OccupancyRate()
    {
        using var d = new HotelDb();

        int active = d.Rooms.Count(x => x.Active);

        if (active == 0)
            return 0;

        return Math.Round(
            OccupiedRooms() * 100.0 / active,
            2);
    }

    public static decimal TotalRevenue()
    {
        using var d = new HotelDb();

        return d.Payments
            .AsEnumerable()
            .Sum(x => x.Amount);
    }

    public static decimal ExpectedRevenue()
    {
        using var d = new HotelDb();

        return d.Bookings
            .Where(x => x.Status != "Cancelled")
            .AsEnumerable()
            .Sum(x => x.Total);
    }

    // ==================== ALERTES ====================

    public static List<Booking> TodayArrivals()
    {
        using var d = new HotelDb();

        var today = DateTime.Today;

        return d.Bookings
            .Where(x =>
                x.Start == today &&
                x.Status == "Confirmed")
            .ToList();
    }

    public static List<Booking> TodayDepartures()
    {
        using var d = new HotelDb();

        var today = DateTime.Today;

        return d.Bookings
            .Where(x =>
                x.End == today &&
                x.Status == "Confirmed")
            .ToList();
    }

    public static List<Booking> PendingPayments()
    {
        using var d = new HotelDb();

        var payments = d.Payments
            .AsEnumerable()
            .GroupBy(x => x.BookingId)
            .ToDictionary(
                g => g.Key,
                g => g.Sum(x => x.Amount));

        return d.Bookings
            .Where(x => x.Status != "Cancelled")
            .AsEnumerable()
            .Where(b =>
                payments.GetValueOrDefault(b.Id) < b.Total)
            .ToList();
    }

    // ==================== PDF ET QR CODE ====================

    public static byte[] Pdf(Booking b)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        using var g = new QRCodeGenerator();

        using var data = g.CreateQrCode(
            "ROYAL-" + b.Id,
            ECC(),
            true);

        using var qr = new PngByteQRCode(data);

        var img = qr.GetGraphic(8);

        return Document.Create(c => c.Page(p =>
        {
            p.Margin(40);

            p.Header()
                .Text("ROYAL HOTEL | Bon de réservation")
                .FontSize(24)
                .FontColor("#123C30");

            p.Content().Column(x =>
            {
                x.Spacing(15);

                x.Item()
                    .Text("ROYAL HOTEL MARRAKECH")
                    .FontSize(18)
                    .FontColor("#947037");

                x.Item().Text(
                    $"Référence : RH-{b.Id}\n" +
                    $"Chambre : {b.RoomId}\n" +
                    $"Arrivée : {b.Start:d}\n" +
                    $"Départ : {b.End:d}\n" +
                    $"Nombre de nuits : {(b.End - b.Start).Days}\n" +
                    $"Total : {b.Total} MAD\n" +
                    $"Statut : {b.Status}");

                x.Item()
                    .Width(120)
                    .Image(img);

                x.Item()
                    .Text(
                        b.Status == "Cancelled"
                        ? "Ce bon correspond à une réservation annulée."
                        : "Merci d'avoir choisi Royal Hotel.")
                    .FontSize(12)
                    .FontColor("#947037");
            });

            p.Footer()
                .AlignCenter()
                .Text("Royal Hotel Marrakech | Service Réservation")
                .FontSize(10);
        })).GeneratePdf();
    }

    static QRCodeGenerator.ECCLevel ECC()
    {
        return QRCodeGenerator.ECCLevel.Q;
    }

    // ==================== EMAIL ASYNCHRONE ====================

    public static async Task Notify(string email, Booking b)
    {
        var host = Environment.GetEnvironmentVariable(
            "HOTEL_SMTP_HOST");

        if (string.IsNullOrEmpty(host))
        {
            Log("SMTP not configured for booking " + b.Id);
            return;
        }

        using var smtp = new SmtpClient(
            host,
            int.Parse(
                Environment.GetEnvironmentVariable(
                    "HOTEL_SMTP_PORT") ?? "587"))
        {
            EnableSsl = true,

            Credentials = new System.Net.NetworkCredential(
                Environment.GetEnvironmentVariable(
                    "HOTEL_SMTP_USER"),
                Environment.GetEnvironmentVariable(
                    "HOTEL_SMTP_PASSWORD"))
        };

        using var msg = new MailMessage(
            Environment.GetEnvironmentVariable(
                "HOTEL_SMTP_FROM")!,
            email,
            "Royal Hotel — Confirmation",
            $"Bonjour,\n\n" +
            $"Votre réservation RH-{b.Id} est confirmée.\n\n" +
            $"Arrivée : {b.Start:d}\n" +
            $"Départ : {b.End:d}\n" +
            $"Montant : {b.Total} MAD\n\n" +
            $"Votre bon de réservation est joint à cet email.\n\n" +
            $"Merci d'avoir choisi Royal Hotel Marrakech.");

        var pdf = Pdf(b);

        msg.Attachments.Add(
            new Attachment(
                new MemoryStream(pdf),
                $"RH-{b.Id}.pdf",
                "application/pdf"));

        await smtp.SendMailAsync(msg);

        Log("Email envoyé pour réservation RH-" + b.Id);
    }
}