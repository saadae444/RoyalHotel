# Royal Hotel Reservation — 4IIR G6
Saad Ait Errami · Oussama El Attaoui · Kawtar Mabrour · Karima Ait El Mahjoub · Abdellah Chabbi

## macOS / front-office
Installer le SDK .NET 8 ARM64 (et le runtime ASP.NET Core 8). Dans ce dossier :
```bash
export HOTEL_ADMIN_PASSWORD='ChoisirUnMotDePasseFort'
dotnet restore RoyalHotel.Web
dotnet run --project RoyalHotel.Web --urls http://localhost:5080
```
Ouvrir http://localhost:5080. Créer un compte client. Deux types de chambres sont initialisés. Le mot de passe admin est initialisé uniquement lors de la première création du compte.

## Windows / back-office
PowerShell :
```powershell
$env:HOTEL_ADMIN_PASSWORD='ChoisirUnMotDePasseFort'
dotnet run --project RoyalHotel.Desktop
```
Compte admin : admin@royal.local. Pour partager les données entre les deux applications sur un même ordinateur, utiliser le même HOTEL_DB (chemin absolu). SQLite n'est pas prévu ici pour synchroniser deux ordinateurs distincts ; pour la production, migrer vers un serveur de données.

## SMTP
Configurer HOTEL_SMTP_HOST, HOTEL_SMTP_PORT, HOTEL_SMTP_USER, HOTEL_SMTP_PASSWORD, HOTEL_SMTP_FROM. Sans configuration, les envois sont ignorés et journalisés. Ne pas committer les secrets.

## État et limites
Code source non compilé ni testé dans l'environnement de génération (SDK absent). Vérifier la restauration NuGet, les interfaces et les scénarios avant remise. Le dashboard affiche des indicateurs et les arrivées du jour, pas de graphiques. Import Excel/CSV limité aux types de chambres (colonnes Id, Name, Description, Image, Price). Les réservations sont créées via le web ; les modifications directes dans la grille administrateur nécessitent encore des validations métier supplémentaires. Les paiements sont des enregistrements administratifs, pas un paiement bancaire en ligne. Pas de photos fournies : utiliser des URL autorisées ou des fichiers locaux dans wwwroot. Les alertes se limitent aux arrivées du jour. Les employés sont gérés mais seuls les administrateurs accèdent au desktop. GitHub : créer un dépôt puis pousser le code. Aucun lien distant créé.

## GitHub
```bash
git init
git add .
git commit -m "Initial Royal Hotel project"
```
Créer un dépôt GitHub puis suivre ses instructions de push.

## Version premium
Huit nouvelles catégories ajoutées sans supprimer les anciennes réservations. Les photos sont des URL Unsplash illustratives, connexion Internet nécessaire; elles ne sont pas vérifiées dans cet environnement. Les pages gastronomie, spa et expériences sont informatives. Aucun paiement en ligne réel. Le SDK .NET est indisponible ici: compilation et tests à réaliser. Les limites du back-office de la version initiale subsistent.
Pour une base de démonstration séparée: export HOTEL_DB="$HOME/royalhotel-premium.db" avant le lancement.
