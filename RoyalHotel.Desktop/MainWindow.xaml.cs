using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.EntityFrameworkCore;
using RoyalHotel.Core;
using ClosedXML.Excel;
using Microsoft.Win32;
using System.IO;
using System.Collections;
using System.Reflection;
using System.Globalization;

namespace RoyalHotel.Desktop;

public partial class MainWindow : Window
{
    HotelDb d = new();

    string section = "";
    IList rows = new ArrayList();

    int page = 0;

    const int PageSize = 20;

    TextBox search = new();

    string sortProperty = "Id";
    bool sortDescending = false;

    public MainWindow()
    {
        InitializeComponent();

        HotelDb.Init();

        Loaded += (_, _) => Login();

        Closed += (_, _) => d.Dispose();

        Grid.Sorting += (_, e) =>
        {
            e.Handled = true;

            string property = e.Column.SortMemberPath;

            if (string.IsNullOrWhiteSpace(property))
                return;

            if (sortProperty == property)
                sortDescending = !sortDescending;
            else
            {
                sortProperty = property;
                sortDescending = false;
            }

            page = 0;
            ShowRows();
        };
    }

    // ==================== BOUTONS ====================

    void Button(Panel p, string title, Action action)
    {
        var b = new Button
        {
            Content = title,
            Margin = new Thickness(4),
            Padding = new Thickness(12),
            Background = new SolidColorBrush(
                Color.FromRgb(198, 161, 91))
        };

        b.Click += (_, _) =>
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                MessageBox.Show(
                    e.Message,
                    "Royal Hotel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        };

        p.Children.Add(b);
    }

    // ==================== AUTHENTIFICATION ====================

    void Login()
    {
        var win = new Window
        {
            Title = "Authentification direction",
            Width = 450,
            Height = 320,
            Owner = this,
            WindowStartupLocation =
                WindowStartupLocation.CenterOwner
        };

        var panel = new StackPanel
        {
            Margin = new Thickness(20)
        };

        panel.Children.Add(new TextBlock
        {
            Text = "ROYAL HOTEL — DIRECTION",
            FontSize = 22,
            Foreground = Brushes.DarkGreen,
            Margin = new Thickness(0, 0, 0, 20)
        });

        var email = new TextBox
        {
            Text = "admin@royal.local"
        };

        var pw = new PasswordBox
        {
            Padding = new Thickness(10)
        };

        panel.Children.Add(new TextBlock
        {
            Text = "Email"
        });

        panel.Children.Add(email);

        panel.Children.Add(new TextBlock
        {
            Text = "Mot de passe"
        });

        panel.Children.Add(pw);

        Button(panel, "Connexion", () =>
        {
            var a = d.Accounts.SingleOrDefault(x =>
                x.Email == email.Text.Trim().ToLower() &&
                x.Role == "Admin");

            if (a != null &&
                Hotel.Verify(pw.Password, a.PasswordHash))
            {
                Hotel.Log("Connexion administrateur " + a.Id);

                win.DialogResult = true;
            }
            else
            {
                MessageBox.Show("Accès refusé.");
            }
        });

        win.Content = panel;

        if (win.ShowDialog() != true)
        {
            Close();
            return;
        }

        Nav.Children.Clear();

        foreach (var s in new[]
        {
            "Dashboard",
            "Employés",
            "Clients",
            "Types",
            "Chambres",
            "Réservations",
            "Paiements",
            "Alertes"
        })
        {
            Button(Nav, s, () =>
            {
                section = s;
                page = 0;
                sortProperty = "Id";
                sortDescending = false;

                Refresh();
            });
        }

        Button(Nav, "Déconnexion", () =>
        {
            Hotel.Log("Déconnexion administrateur");
            Close();
        });

        section = "Dashboard";

        Refresh();
    }

    // ==================== ACTUALISATION ====================

    void Refresh()
    {
        d.Dispose();
        d = new HotelDb();

        Actions.Children.Clear();

        Grid.ItemsSource = null;
        Grid.IsReadOnly = false;

        Info.Text = "";

        if (section == "Dashboard")
        {
            ShowDashboard();
            return;
        }

        if (section == "Alertes")
        {
            ShowAlerts();
            return;
        }

        rows = section switch
        {
            "Employés" => d.Accounts
                .Where(x => x.Role != "Client")
                .ToList(),

            "Clients" => d.Accounts
                .Where(x => x.Role == "Client")
                .ToList(),

            "Types" => d.RoomTypes.ToList(),

            "Chambres" => d.Rooms.ToList(),

            "Réservations" => d.Bookings.ToList(),

            _ => d.Payments.ToList()
        };

        search = new TextBox
        {
            Width = 180
        };

        Actions.Children.Add(search);

        Button(Actions, "Filtrer", () =>
        {
            page = 0;
            ShowRows();
        });

        Button(Actions, "Précédent", () =>
        {
            page = Math.Max(0, page - 1);
            ShowRows();
        });

        Button(Actions, "Suivant", () =>
        {
            page++;
            ShowRows();
        });

        Button(Actions, "Ajouter", Add);

        Button(Actions, "Enregistrer", SaveChanges);

        Button(Actions, "Supprimer", Delete);

        Button(Actions, "Excel", () => Export(true));

        Button(Actions, "CSV", () => Export(false));

        if (section == "Types" ||
            section == "Clients" ||
            section == "Chambres")
        {
            Button(Actions, "Importer", Import);
        }

        Button(Actions, "Actualiser", Refresh);

        if (section == "Réservations")
        {
            Grid.IsReadOnly = true;

            Button(Actions, "Modifier réservation",
                EditBooking);

            Button(Actions, "Annuler réservation",
                CancelBooking);

            Button(Actions, "Situation paiement",
                PaymentDetails);

            Button(Actions, "PDF + QR", ExportPdf);
        }

        if (section == "Paiements")
        {
            Grid.IsReadOnly = true;
        }

        ShowRows();
    }

    // ==================== DASHBOARD ====================

    void ShowDashboard()
    {
        Grid.IsReadOnly = true;

        int clients = Hotel.TotalClients();
        int rooms = Hotel.TotalRooms();
        int occupied = Hotel.OccupiedRooms();
        int available = Hotel.AvailableRooms();

        double rate = Hotel.OccupancyRate();

        var indicators = new[]
        {
            new
            {
                Indicateur = "Nombre de clients",
                Valeur = clients.ToString()
            },

            new
            {
                Indicateur = "Nombre de chambres",
                Valeur = rooms.ToString()
            },

            new
            {
                Indicateur = "Chambres occupées aujourd'hui",
                Valeur = occupied.ToString()
            },

            new
            {
                Indicateur = "Chambres disponibles aujourd'hui",
                Valeur = available.ToString()
            },

            new
            {
                Indicateur = "Taux d'occupation",
                Valeur = $"{rate:F2} %"
            },

            new
            {
                Indicateur = "Total réservations",
                Valeur = Hotel.TotalBookings().ToString()
            },

            new
            {
                Indicateur = "Réservations confirmées",
                Valeur = Hotel.ConfirmedBookings().ToString()
            },

            new
            {
                Indicateur = "Réservations annulées",
                Valeur = Hotel.CancelledBookings().ToString()
            },

            new
            {
                Indicateur = "Montant encaissé",
                Valeur = $"{Hotel.TotalRevenue():N2} MAD"
            },

            new
            {
                Indicateur = "Montant des réservations non annulées",
                Valeur = $"{Hotel.ExpectedRevenue():N2} MAD"
            },

            new
            {
                Indicateur = "Arrivées aujourd'hui",
                Valeur = Hotel.TodayArrivals().Count.ToString()
            },

            new
            {
                Indicateur = "Départs aujourd'hui",
                Valeur = Hotel.TodayDepartures().Count.ToString()
            },

            new
            {
                Indicateur = "Réservations non soldées",
                Valeur = Hotel.PendingPayments().Count.ToString()
            }
        };

        Grid.ItemsSource = indicators;

        Info.Text =
            $"TABLEAU DE BORD | Occupation : {rate:F2} %";

        var bar = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Value = rate,
            Width = 250,
            Height = 25,
            Margin = new Thickness(10),
            Foreground = new SolidColorBrush(
                Color.FromRgb(198, 161, 91))
        };

        Actions.Children.Add(bar);

        Button(Actions, "Graphique d'occupation",
            ShowOccupancyChart);

        Button(Actions, "Actualiser", Refresh);

        Button(Actions, "Voir les alertes", () =>
        {
            section = "Alertes";
            Refresh();
        });
    }

    // ==================== GRAPHIQUE ====================

    void ShowOccupancyChart()
    {
        int occupied = Hotel.OccupiedRooms();
        int available = Hotel.AvailableRooms();

        double rate = Hotel.OccupancyRate();

        var win = new Window
        {
            Title = "Statistiques d'occupation",
            Width = 600,
            Height = 420,
            Owner = this,
            WindowStartupLocation =
                WindowStartupLocation.CenterOwner,
            Background = Brushes.White
        };

        var panel = new StackPanel
        {
            Margin = new Thickness(30)
        };

        panel.Children.Add(new TextBlock
        {
            Text = "Occupation des chambres",
            FontSize = 26,
            Foreground = Brushes.DarkGreen
        });

        panel.Children.Add(new TextBlock
        {
            Text = $"{rate:F2} %",
            FontSize = 42,
            Foreground = Brushes.DarkGoldenrod,
            Margin = new Thickness(0, 15, 0, 15)
        });

        panel.Children.Add(new TextBlock
        {
            Text = $"Chambres occupées : {occupied}"
        });

        panel.Children.Add(new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Value = rate,
            Height = 35,
            Foreground = Brushes.DarkGreen,
            Margin = new Thickness(0, 10, 0, 20)
        });

        panel.Children.Add(new TextBlock
        {
            Text = $"Chambres disponibles : {available}"
        });

        panel.Children.Add(new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Value = occupied + available == 0
                ? 0
                : 100 - rate,
            Height = 35,
            Foreground = Brushes.Goldenrod,
            Margin = new Thickness(0, 10, 0, 20)
        });

        Button(panel, "Fermer", () => win.Close());

        win.Content = panel;

        win.ShowDialog();
    }

    // ==================== ALERTES ====================

    void ShowAlerts()
    {
        Grid.IsReadOnly = true;

        var alerts = new List<AlertItem>();

        foreach (var b in Hotel.TodayArrivals())
        {
            alerts.Add(new AlertItem
            {
                Type = "Arrivée",
                Reference = $"RH-{b.Id}",
                Message = $"Arrivée chambre {b.RoomId}",
                Priorite = "Aujourd'hui"
            });
        }

        foreach (var b in Hotel.TodayDepartures())
        {
            alerts.Add(new AlertItem
            {
                Type = "Départ",
                Reference = $"RH-{b.Id}",
                Message = $"Départ chambre {b.RoomId}",
                Priorite = "Aujourd'hui"
            });
        }

        foreach (var b in Hotel.PendingPayments())
        {
            alerts.Add(new AlertItem
            {
                Type = "Paiement",
                Reference = $"RH-{b.Id}",
                Message =
                    $"Reste à payer : " +
                    $"{Hotel.GetRemainingAmount(b.Id):N2} MAD",

                Priorite = b.End.Date <= DateTime.Today
                    ? "À vérifier"
                    : "À suivre"
            });
        }

        Grid.ItemsSource = alerts;

        Info.Text = $"{alerts.Count} alertes opérationnelles";

        Button(Actions, "Actualiser", Refresh);
    }

    public class AlertItem
    {
        public string Type { get; set; } = "";
        public string Reference { get; set; } = "";
        public string Message { get; set; } = "";
        public string Priorite { get; set; } = "";
    }

    // ==================== FILTRAGE ET TRI ====================

    void ShowRows()
    {
        if (section == "Dashboard" ||
            section == "Alertes")
            return;

        IEnumerable<object> filtered = rows.Cast<object>()
            .Where(o => o.GetType()
                .GetProperties()
                .Where(p => p.Name != "PasswordHash")
                .Any(p => Convert.ToString(p.GetValue(o))
                    ?.Contains(
                        search.Text,
                        StringComparison.OrdinalIgnoreCase)
                    == true));

        if (!string.IsNullOrWhiteSpace(sortProperty))
        {
            filtered = sortDescending
                ? filtered.OrderByDescending(o =>
                    o.GetType()
                        .GetProperty(sortProperty)
                        ?.GetValue(o))

                : filtered.OrderBy(o =>
                    o.GetType()
                        .GetProperty(sortProperty)
                        ?.GetValue(o));
        }

        var list = filtered.ToList();

        int totalPages = Math.Max(
            1,
            (list.Count + PageSize - 1) / PageSize);

        page = Math.Clamp(page, 0, totalPages - 1);

        Grid.ItemsSource = list
            .Skip(page * PageSize)
            .Take(PageSize)
            .ToList();

        Info.Text =
            $"{section} | Page {page + 1}/{totalPages}" +
            $" | {list.Count} résultats";

        foreach (var c in Grid.Columns)
        {
            string header = c.Header?.ToString() ?? "";

            if (header == "PasswordHash")
                c.Visibility = Visibility.Collapsed;

            if (header == "Id" || header == "Role")
                c.IsReadOnly = true;
        }
    }

    // ==================== VALIDATION ====================

    void ValidateObject(object o)
    {
        if (o is Account a)
        {
            a.Name = a.Name.Trim();
            a.Email = a.Email.Trim().ToLower();

            if (string.IsNullOrWhiteSpace(a.Name))
                throw new Exception("Nom obligatoire.");

            if (!a.Email.Contains('@'))
                throw new Exception("Email invalide.");

            if (d.Accounts.Any(x =>
                x.Email == a.Email && x.Id != a.Id))
            {
                throw new Exception("Email déjà utilisé.");
            }
        }

        if (o is RoomType t)
        {
            t.Name = t.Name.Trim();

            if (string.IsNullOrWhiteSpace(t.Name))
                throw new Exception("Nom obligatoire.");

            if (t.Price <= 0)
                throw new Exception("Tarif invalide.");

            if (d.RoomTypes.Any(x =>
                x.Name == t.Name && x.Id != t.Id))
            {
                throw new Exception(
                    "Ce type de chambre existe déjà.");
            }
        }

        if (o is Room r)
        {
            r.Number = r.Number.Trim();

            if (string.IsNullOrWhiteSpace(r.Number))
                throw new Exception(
                    "Numéro de chambre obligatoire.");

            if (!d.RoomTypes.Any(x => x.Id == r.RoomTypeId))
                throw new Exception("Type de chambre inexistant.");

            if (d.Rooms.Any(x =>
                x.Number == r.Number && x.Id != r.Id))
            {
                throw new Exception(
                    "Ce numéro de chambre existe déjà.");
            }

            if (!r.Active && d.Bookings.Any(x =>
                x.RoomId == r.Id &&
                x.Status != "Cancelled" &&
                x.End > DateTime.Today))
            {
                throw new Exception(
                    "Cette chambre possède des réservations actives.");
            }
        }
    }

    // ==================== AJOUT ====================

    void Add()
    {
        if (section == "Réservations")
        {
            AddBooking();
            return;
        }

        if (section == "Paiements")
        {
            AddPayment();
            return;
        }

        object o = section switch
        {
            "Employés" => new Account
            {
                Role = "Employee"
            },

            "Clients" => new Account(),

            "Types" => new RoomType(),

            _ => new Room()
        };

        var win = new Window
        {
            Title = "Nouvelle fiche — " + section,
            Width = 500,
            Height = 600,
            Owner = this,
            WindowStartupLocation =
                WindowStartupLocation.CenterOwner
        };

        var panel = new StackPanel
        {
            Margin = new Thickness(20)
        };

        var fields =
            new Dictionary<PropertyInfo, TextBox>();

        foreach (var p in o.GetType()
            .GetProperties()
            .Where(p =>
                p.Name != "Id" &&
                p.Name != "PasswordHash" &&
                p.Name != "Role"))
        {
            panel.Children.Add(new TextBlock
            {
                Text = p.Name
            });

            var t = new TextBox
            {
                Text = Convert.ToString(p.GetValue(o))
            };

            panel.Children.Add(t);

            fields[p] = t;
        }

        var pw = new PasswordBox();

        if (o is Account)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "Mot de passe"
            });

            panel.Children.Add(pw);
        }

        Button(panel, "Créer", () =>
        {
            foreach (var f in fields)
            {
                f.Key.SetValue(
                    o,
                    Convert.ChangeType(
                        f.Value.Text,
                        f.Key.PropertyType));
            }

            if (o is Account a)
            {
                if (pw.Password.Length < 8)
                    throw new Exception(
                        "8 caractères minimum.");

                a.PasswordHash = Hotel.Hash(pw.Password);
            }

            ValidateObject(o);

            d.Add(o);

            try
            {
                d.SaveChanges();
            }
            catch
            {
                d.Entry(o).State = EntityState.Detached;
                throw;
            }

            Hotel.Log("Admin création " + section);

            win.Close();

            Refresh();

            MessageBox.Show("Création réussie.");
        });

        win.Content = new ScrollViewer
        {
            Content = panel
        };

        win.ShowDialog();
    }

    // ==================== CREER UNE RESERVATION ====================

    void AddBooking()
    {
        BookingForm(null);
    }

    void EditBooking()
    {
        if (Grid.SelectedItem is not Booking b)
        {
            MessageBox.Show(
                "Sélectionnez une réservation.");
            return;
        }

        BookingForm(b);
    }

    void BookingForm(Booking? existing)
    {
        var win = new Window
        {
            Title = existing == null
                ? "Nouvelle réservation"
                : "Modifier la réservation",

            Width = 500,
            Height = 520,
            Owner = this,
            WindowStartupLocation =
                WindowStartupLocation.CenterOwner
        };

        var panel = new StackPanel
        {
            Margin = new Thickness(25)
        };

        var clients = new ComboBox
        {
            ItemsSource = d.Accounts
                .Where(x => x.Role == "Client")
                .ToList(),

            DisplayMemberPath = "Name",
            SelectedValuePath = "Id",
            Margin = new Thickness(0, 5, 0, 15)
        };

        var rooms = new ComboBox
        {
            ItemsSource = d.Rooms
                .Where(x => x.Active)
                .ToList(),

            DisplayMemberPath = "Number",
            SelectedValuePath = "Id",
            Margin = new Thickness(0, 5, 0, 15)
        };

        var start = new DatePicker
        {
            SelectedDate =
                existing?.Start ?? DateTime.Today
        };

        var end = new DatePicker
        {
            SelectedDate =
                existing?.End ?? DateTime.Today.AddDays(1)
        };

        if (existing != null)
        {
            clients.SelectedValue = existing.AccountId;
            clients.IsEnabled = false;

            rooms.SelectedValue = existing.RoomId;
        }

        panel.Children.Add(new TextBlock
        {
            Text = "Client"
        });

        panel.Children.Add(clients);

        panel.Children.Add(new TextBlock
        {
            Text = "Chambre"
        });

        panel.Children.Add(rooms);

        panel.Children.Add(new TextBlock
        {
            Text = "Date d'arrivée"
        });

        panel.Children.Add(start);

        panel.Children.Add(new TextBlock
        {
            Text = "Date de départ",
            Margin = new Thickness(0, 15, 0, 0)
        });

        panel.Children.Add(end);

        Button(panel, "Vérifier disponibilité", () =>
        {
            if (rooms.SelectedValue is not int roomId ||
                start.SelectedDate == null ||
                end.SelectedDate == null)
            {
                throw new Exception(
                    "Complétez les informations.");
            }

            bool available = Hotel.IsAvailable(
                roomId,
                start.SelectedDate.Value,
                end.SelectedDate.Value,
                existing?.Id ?? 0);

            MessageBox.Show(
                available
                    ? "Chambre disponible."
                    : "Chambre indisponible ou dates invalides.");
        });

        Button(panel, "Confirmer", () =>
        {
            if (clients.SelectedValue is not int accountId ||
                rooms.SelectedValue is not int roomId ||
                start.SelectedDate == null ||
                end.SelectedDate == null)
            {
                throw new Exception(
                    "Tous les champs sont obligatoires.");
            }

            if (existing == null)
            {
                var booking = Hotel.Reserve(
                    accountId,
                    roomId,
                    start.SelectedDate.Value,
                    end.SelectedDate.Value);

                MessageBox.Show(
                    $"Réservation RH-{booking.Id} créée.\n" +
                    $"Total : {booking.Total:N2} MAD");
            }
            else
            {
                Hotel.UpdateBooking(
                    existing.Id,
                    roomId,
                    start.SelectedDate.Value,
                    end.SelectedDate.Value);

                MessageBox.Show(
                    "Réservation modifiée.");
            }

            win.Close();

            Refresh();
        });

        win.Content = new ScrollViewer
        {
            Content = panel
        };

        win.ShowDialog();
    }

    // ==================== ANNULATION ====================

    void CancelBooking()
    {
        if (Grid.SelectedItem is not Booking b)
        {
            MessageBox.Show(
                "Sélectionnez une réservation.");
            return;
        }

        if (MessageBox.Show(
            $"Annuler la réservation RH-{b.Id} ?\n" +
            "Aucun remboursement automatique ne sera effectué.",
            "Confirmation",
            MessageBoxButton.YesNo)
            != MessageBoxResult.Yes)
        {
            return;
        }

        Hotel.CancelBooking(b.Id, b.AccountId);

        Refresh();

        MessageBox.Show("Réservation annulée.");
    }

    // ==================== PAIEMENTS ====================

    void AddPayment()
    {
        var win = new Window
        {
            Title = "Nouveau paiement",
            Width = 480,
            Height = 420,
            Owner = this,
            WindowStartupLocation =
                WindowStartupLocation.CenterOwner
        };

        var panel = new StackPanel
        {
            Margin = new Thickness(25)
        };

        var bookings = new ComboBox
        {
            ItemsSource = Hotel.PendingPayments(),
            DisplayMemberPath = "Id",
            SelectedValuePath = "Id"
        };

        var amount = new TextBox();

        var method = new ComboBox
        {
            ItemsSource = new[]
            {
                "Cash",
                "Card",
                "Bank Transfer",
                "Cheque"
            },

            SelectedIndex = 0
        };

        var remaining = new TextBlock
        {
            Margin = new Thickness(0, 10, 0, 10),
            Foreground = Brushes.DarkGreen
        };

        bookings.SelectionChanged += (_, _) =>
        {
            if (bookings.SelectedValue is int id)
            {
                remaining.Text =
                    $"Reste à payer : " +
                    $"{Hotel.GetRemainingAmount(id):N2} MAD";
            }
        };

        panel.Children.Add(new TextBlock
        {
            Text = "Réservation"
        });

        panel.Children.Add(bookings);

        panel.Children.Add(remaining);

        panel.Children.Add(new TextBlock
        {
            Text = "Montant du paiement (MAD)"
        });

        panel.Children.Add(amount);

        panel.Children.Add(new TextBlock
        {
            Text = "Mode de paiement"
        });

        panel.Children.Add(method);

        Button(panel, "Enregistrer paiement", () =>
        {
            if (bookings.SelectedValue is not int id)
                throw new Exception(
                    "Sélectionnez une réservation.");

            if (!decimal.TryParse(
                amount.Text,
                out decimal value))
            {
                throw new Exception("Montant invalide.");
            }

            Hotel.AddPayment(
                id,
                value,
                method.SelectedItem?.ToString() ?? "");

            win.Close();

            Refresh();

            MessageBox.Show("Paiement enregistré.");
        });

        win.Content = panel;

        win.ShowDialog();
    }

    void PaymentDetails()
    {
        if (Grid.SelectedItem is not Booking b)
        {
            MessageBox.Show(
                "Sélectionnez une réservation.");
            return;
        }

        decimal paid = Hotel.GetPaidAmount(b.Id);
        decimal remaining = Hotel.GetRemainingAmount(b.Id);

        MessageBox.Show(
            $"Réservation RH-{b.Id}\n\n" +
            $"Montant total : {b.Total:N2} MAD\n" +
            $"Montant payé : {paid:N2} MAD\n" +
            $"Reste à payer : {remaining:N2} MAD\n" +
            $"Statut : {b.Status}",
            "Situation financière");
    }

    // ==================== ENREGISTREMENT ====================

    void SaveChanges()
    {
        if (section == "Réservations" ||
            section == "Paiements")
        {
            MessageBox.Show(
                "Utilisez les actions dédiées.");
            return;
        }

        if (!Grid.CommitEdit(DataGridEditingUnit.Cell, true) ||
            !Grid.CommitEdit(DataGridEditingUnit.Row, true))
        {
            throw new Exception(
                "Corrigez les valeurs saisies.");
        }

        foreach (var entry in d.ChangeTracker.Entries()
            .Where(x => x.State == EntityState.Modified)
            .ToList())
        {
            ValidateObject(entry.Entity);
        }

        d.SaveChanges();

        Hotel.Log("Admin update " + section);

        Refresh();

        MessageBox.Show(
            "Modifications enregistrées.");
    }

    // ==================== SUPPRESSION ====================

    void Delete()
    {
        if (Grid.SelectedItem is not object o)
        {
            MessageBox.Show("Sélectionnez une ligne.");
            return;
        }

        if (o is Account a)
        {
            if (a.Role == "Admin")
                throw new Exception(
                    "Suppression administrateur interdite.");

            if (d.Bookings.Any(x => x.AccountId == a.Id))
                throw new Exception(
                    "Ce compte possède des réservations.");
        }

        if (o is RoomType t &&
            d.Rooms.Any(x => x.RoomTypeId == t.Id))
        {
            throw new Exception(
                "Ce type contient des chambres.");
        }

        if (o is Room r &&
            d.Bookings.Any(x => x.RoomId == r.Id))
        {
            throw new Exception(
                "Cette chambre possède un historique.");
        }

        if (o is Booking)
        {
            throw new Exception(
                "Utilisez l'annulation pour conserver l'historique.");
        }

        if (o is Payment)
        {
            throw new Exception(
                "Suppression des paiements interdite.");
        }

        if (MessageBox.Show(
            "Confirmer la suppression ?",
            "Confirmation",
            MessageBoxButton.YesNo)
            != MessageBoxResult.Yes)
        {
            return;
        }

        d.Remove(o);

        try
        {
            d.SaveChanges();
        }
        catch
        {
            d.Entry(o).State = EntityState.Unchanged;
            throw;
        }

        Hotel.Log("Admin suppression " + section);

        Refresh();

        MessageBox.Show("Suppression réussie.");
    }

    // ==================== PDF ET QR CODE ====================

    void ExportPdf()
    {
        if (Grid.SelectedItem is not Booking b)
        {
            MessageBox.Show(
                "Sélectionnez une réservation.");
            return;
        }

        var f = new SaveFileDialog
        {
            Filter = "PDF|*.pdf",
            FileName = $"RH-{b.Id}.pdf"
        };

        if (f.ShowDialog() == true)
        {
            File.WriteAllBytes(
                f.FileName,
                Hotel.Pdf(b));

            MessageBox.Show("PDF généré avec succès.");
        }
    }

    // ==================== EXPORT EXCEL ET CSV ====================

    PropertyInfo[] Props(Type t)
    {
        return t.GetProperties()
            .Where(p => p.Name != "PasswordHash")
            .ToArray();
    }

    void Export(bool excel)
    {
        if (rows.Count == 0)
        {
            MessageBox.Show(
                "Aucune donnée à exporter.");
            return;
        }

        var f = new SaveFileDialog
        {
            Filter = excel
                ? "Excel|*.xlsx"
                : "CSV|*.csv",

            FileName = $"RoyalHotel_{section}"
        };

        if (f.ShowDialog() != true)
            return;

        var ps = Props(rows[0]!.GetType());

        var data = new List<string[]>
        {
            ps.Select(p => p.Name).ToArray()
        };

        foreach (var o in rows)
        {
            data.Add(ps.Select(p =>
                Convert.ToString(
                    p.GetValue(o),
                    CultureInfo.InvariantCulture) ?? "")
                .ToArray());
        }

        if (excel)
        {
            using var book = new XLWorkbook();

            var sheet = book.AddWorksheet("Royal Hotel");

            for (int i = 0; i < data.Count; i++)
            {
                for (int j = 0; j < ps.Length; j++)
                {
                    sheet.Cell(i + 1, j + 1).Value =
                        data[i][j];
                }
            }

            var header = sheet.Range(
                1, 1, 1, ps.Length);

            header.Style.Fill.BackgroundColor =
                XLColor.DarkGreen;

            header.Style.Font.FontColor =
                XLColor.White;

            header.Style.Font.Bold = true;

            sheet.Columns().AdjustToContents();

            sheet.SheetView.FreezeRows(1);

            book.SaveAs(f.FileName);
        }
        else
        {
            File.WriteAllLines(
                f.FileName,

                data.Select(r =>
                    string.Join(",", r.Select(v =>
                        "\"" +
                        v.Replace("\"", "\"\"") +
                        "\""))),

                new System.Text.UTF8Encoding(true));
        }

        Hotel.Log("Export " + section);

        MessageBox.Show("Exportation réussie.");
    }

    // ==================== IMPORT EXCEL ET CSV ====================

    void Import()
    {
        var f = new OpenFileDialog
        {
            Filter = "Excel ou CSV|*.xlsx;*.csv"
        };

        if (f.ShowDialog() != true)
            return;

        var lines = new List<string[]>();

        if (Path.GetExtension(f.FileName)
            .Equals(".xlsx",
                StringComparison.OrdinalIgnoreCase))
        {
            using var book = new XLWorkbook(f.FileName);

            var sheet = book.Worksheet(1);

            int columns =
                sheet.LastColumnUsed()?.ColumnNumber() ?? 0;

            if (columns == 0)
                throw new Exception("Fichier vide.");

            foreach (var r in sheet.RowsUsed())
            {
                lines.Add(
                    r.Cells(1, columns)
                        .Select(c => c.GetString())
                        .ToArray());
            }
        }
        else
        {
            using var parser =
                new Microsoft.VisualBasic.FileIO
                    .TextFieldParser(f.FileName);

            parser.SetDelimiters(",");

            parser.HasFieldsEnclosedInQuotes = true;

            while (!parser.EndOfData)
            {
                lines.Add(parser.ReadFields()!);
            }
        }

        if (lines.Count < 2)
            throw new Exception(
                "Aucune donnée à importer.");

        var headers = lines[0]
            .Select(x => x.Trim())
            .ToArray();

        string Read(string[] row, string name)
        {
            int index = Array.FindIndex(
                headers,
                h => h.Equals(
                    name,
                    StringComparison.OrdinalIgnoreCase));

            if (index < 0 || index >= row.Length)
                throw new Exception(
                    "Colonne manquante : " + name);

            return row[index].Trim();
        }

        int added = 0;

        using var importDb = new HotelDb();

        using var tx = importDb.Database.BeginTransaction();

        foreach (var r in lines.Skip(1))
        {
            if (section == "Types")
            {
                string name = Read(r, "Name");

                if (importDb.RoomTypes.Any(x =>
                    x.Name == name))
                    continue;

                decimal price = decimal.Parse(
                    Read(r, "Price"),
                    CultureInfo.InvariantCulture);

                if (price <= 0 ||
                    string.IsNullOrWhiteSpace(name))
                {
                    throw new Exception(
                        "Type de chambre invalide.");
                }

                importDb.RoomTypes.Add(new RoomType
                {
                    Name = name,
                    Description = Read(r, "Description"),
                    Image = Read(r, "Image"),
                    Price = price
                });
            }
            else if (section == "Chambres")
            {
                string number = Read(r, "Number");

                if (string.IsNullOrWhiteSpace(number))
                    throw new Exception(
                        "Numéro de chambre obligatoire.");

                if (importDb.Rooms.Any(x =>
                    x.Number == number))
                    continue;

                int typeId = int.Parse(
                    Read(r, "RoomTypeId"));

                if (!importDb.RoomTypes.Any(x =>
                    x.Id == typeId))
                {
                    throw new Exception(
                        "Type de chambre introuvable.");
                }

                importDb.Rooms.Add(new Room
                {
                    Number = number,
                    RoomTypeId = typeId,
                    Active = bool.Parse(Read(r, "Active"))
                });
            }
            else if (section == "Clients")
            {
                string email = Read(r, "Email")
                    .ToLower();

                string name = Read(r, "Name");

                string password = Read(r, "Password");

                if (importDb.Accounts.Any(x =>
                    x.Email == email))
                    continue;

                if (!email.Contains('@') ||
                    password.Length < 8 ||
                    string.IsNullOrWhiteSpace(name))
                {
                    throw new Exception(
                        "Informations client invalides.");
                }

                importDb.Accounts.Add(new Account
                {
                    Name = name,
                    Email = email,
                    Role = "Client",
                    PasswordHash = Hotel.Hash(password)
                });
            }
            else
            {
                throw new Exception(
                    "Import non disponible.");
            }

            importDb.SaveChanges();

            added++;
        }

        tx.Commit();

        Hotel.Log(
            $"Import {section} : {added} lignes");

        Refresh();

        MessageBox.Show(
            $"{added} éléments importés avec succès.");
    }
}