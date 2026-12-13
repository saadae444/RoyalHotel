using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using RoyalHotel.Core;

namespace RoyalHotel.Web.Controllers;

public class HomeController : Controller
{
    readonly HotelDb d = new();

    int UserId => int.Parse(
        User.FindFirstValue(ClaimTypes.NameIdentifier)!
    );


    public IActionResult Index()
    {
        return View(d.RoomTypes.OrderBy(x => x.Id).ToList());
    }

    public IActionResult Accommodation(
        string? q, string? sort, int page = 1)
    {
        var items = d.RoomTypes.AsEnumerable()
            .Where(x => string.IsNullOrWhiteSpace(q) ||
                x.Name.Contains(q, StringComparison.OrdinalIgnoreCase));

        items = sort == "price"
            ? items.OrderBy(x => x.Price)
            : sort == "high"
                ? items.OrderByDescending(x => x.Price)
                : items.OrderBy(x => x.Id);

        var list = items.ToList();

        ViewBag.Q = q;
        ViewBag.Sort = sort;
        ViewBag.Pages = Math.Max(1, (list.Count + 7) / 8);
        ViewBag.Page = Math.Clamp(page, 1, (int)ViewBag.Pages);

        return View(
            list.Skip(((int)ViewBag.Page - 1) * 8)
                .Take(8)
                .ToList()
        );
    }

    // ==================== SERVICES ====================

    public IActionResult Dining() => View();

    public IActionResult Spa() => View();

    public IActionResult Experiences() => View();

    public IActionResult Gallery() => View();

    public IActionResult Reservations()
    {
        return RedirectToAction("Accommodation");
    }

    // ==================== DETAILS ====================

    public IActionResult Details(int id)
    {
        var t = d.RoomTypes.Find(id);

        return t == null ? NotFound() : View(t);
    }

    // ==================== AUTHENTIFICATION ====================

    public IActionResult Login() => View();

    public IActionResult Register() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        string email, string password)
    {
        var a = d.Accounts.SingleOrDefault(
            x => x.Email == email.Trim().ToLower()
        );

        if (a == null || !Hotel.Verify(password, a.PasswordHash))
        {
            ViewBag.Error = "Identifiants invalides";
            return View();
        }

        await HttpContext.SignInAsync(
            "Cookies",
            new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim(
                            ClaimTypes.NameIdentifier,
                            a.Id.ToString()
                        ),
                        new Claim(ClaimTypes.Name, a.Name),
                        new Claim(ClaimTypes.Role, a.Role)
                    },
                    "Cookies"
                )
            )
        );

        return RedirectToAction("Index");
    }

    // ==================== INSCRIPTION ====================

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Register(
        string name, string email, string password)
    {
        email = email.Trim().ToLower();

        if (password.Length < 8 ||
            !email.Contains('@') ||
            d.Accounts.Any(x => x.Email == email))
        {
            ViewBag.Error = "Compte invalide ou existant";
            return View();
        }

        d.Accounts.Add(new Account
        {
            Name = name,
            Email = email,
            PasswordHash = Hotel.Hash(password)
        });

        d.SaveChanges();

        return RedirectToAction("Login");
    }

    // ==================== DECONNEXION ====================

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();

        return RedirectToAction("Index");
    }

    // ==================== RESERVATION ====================

    [Authorize]
    public IActionResult Book(int id)
    {
        ViewBag.Type = d.RoomTypes.Find(id);

        if (ViewBag.Type == null)
            return NotFound();

        return View(
            d.Rooms.Where(x => x.RoomTypeId == id && x.Active)
                .ToList()
        );
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(
        int room, DateTime start, DateTime end)
    {
        try
        {
            var b = Hotel.Reserve(UserId, room, start, end);

            try
            {
                await Hotel.Notify(
                    d.Accounts.Find(UserId)!.Email, b
                );
            }
            catch (Exception e)
            {
                Hotel.Log("Email failure: " + e.GetType().Name);
            }

            return RedirectToAction("MyBookings");
        }
        catch (Exception e)
        {
            TempData["Error"] = e.Message;

            return RedirectToAction("Index");
        }
    }

    // ==================== MES RESERVATIONS ====================

    [Authorize]
    public IActionResult MyBookings()
    {
        return View(
            d.Bookings.Where(x => x.AccountId == UserId)
                .OrderByDescending(x => x.Id)
                .ToList()
        );
    }

    // ==================== ANNULATION ====================

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public IActionResult Cancel(int id)
    {
        var booking = d.Bookings.SingleOrDefault(
            x => x.Id == id && x.AccountId == UserId
        );

        if (booking == null)
            return NotFound();

        if (booking.Status != "Confirmed" ||
            booking.Start.Date <= DateTime.Today)
        {
            TempData["Error"] =
                "Cette réservation ne peut pas être annulée.";

            return RedirectToAction("MyBookings");
        }

        booking.Status = "Cancelled";

        d.SaveChanges();

        Hotel.Log("Annulation réservation RH-" + id);

        TempData["Success"] =
            "Votre réservation a été annulée avec succès.";

        return RedirectToAction("MyBookings");
    }

    // ==================== PDF ET QR CODE ====================

    [Authorize]
    public IActionResult Pdf(int id)
    {
        var b = d.Bookings.SingleOrDefault(
            x => x.Id == id && x.AccountId == UserId
        );

        return b == null
            ? NotFound()
            : File(
                Hotel.Pdf(b),
                "application/pdf",
                $"RH-{id}.pdf"
            );
    }
}