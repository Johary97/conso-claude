// Widget de consommation Claude. Compilation : Compiler.cmd (.NET Framework 4, inclus dans Windows).
//   ConsoClaude.exe --capture image.png : enregistre une image de la fenêtre puis quitte
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

class Barre
{
    public string Nom;
    public double Pct;
    public string Reset;
}

class ConsoClaude
{
    const string Xaml = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
        xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Title='Conso Claude' Width='290' SizeToContent='Height'
        WindowStyle='None' AllowsTransparency='True' Background='Transparent'
        ResizeMode='NoResize' Topmost='True' ShowInTaskbar='True' FontFamily='Segoe UI'>
  <Border Background='#F21F1E1D' BorderBrush='#40FFFFFF' BorderThickness='1' CornerRadius='12' Padding='14,10,14,12'>
    <StackPanel>
      <DockPanel Margin='0,0,0,8'>
        <Button x:Name='Fermer' DockPanel.Dock='Right' Content='&#x2715;' Background='Transparent' BorderThickness='0' Foreground='#99FFFFFF' Cursor='Hand' Padding='4,0'/>
        <Button x:Name='Reduire' DockPanel.Dock='Right' Content='&#x2014;' ToolTip='Réduire' Background='Transparent' BorderThickness='0' Foreground='#99FFFFFF' Cursor='Hand' Padding='4,0' Margin='0,0,4,0'/>
        <TextBlock Text='&#x2733;  Consommation Claude' Foreground='#FFD97757' FontWeight='SemiBold' FontSize='13'/>
      </DockPanel>
      <StackPanel x:Name='Barres'/>
      <TextBlock x:Name='Message' Foreground='#FFE8B35A' FontSize='11' TextWrapping='Wrap' Margin='0,0,0,6' Visibility='Collapsed'/>
      <TextBlock x:Name='Maj' Foreground='#66FFFFFF' FontSize='10' Text='Chargement...'/>
    </StackPanel>
  </Border>
</Window>";

    // État partagé entre la collecte (arrière-plan) et la fenêtre.
    static volatile List<Barre> limites;
    static volatile string erreur;
    static DateTime releve;
    static readonly AutoResetEvent forcer = new AutoResetEvent(false);

    static string Racine()
    {
        string d = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
        return string.IsNullOrEmpty(d)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude")
            : d;
    }

    static object Champ(object objet, string nom)
    {
        var d = objet as Dictionary<string, object>;
        object v;
        return d != null && d.TryGetValue(nom, out v) ? v : null;
    }

    // Retourne le délai en secondes avant le prochain relevé.
    static int Relever()
    {
        try
        {
            var json = new JavaScriptSerializer();
            string fichier = Path.Combine(Racine(), ".credentials.json");
            object oauth = File.Exists(fichier)
                ? Champ(json.DeserializeObject(File.ReadAllText(fichier)), "claudeAiOauth")
                : null;
            string jeton = Champ(oauth, "accessToken") as string;
            if (string.IsNullOrEmpty(jeton)) { erreur = "Non connecté : lancez 'claude' puis /login"; return 120; }

            // Le jeton n'est jamais renouvelé ni copié ici : Claude Code s'en charge.
            object expire = Champ(oauth, "expiresAt");
            long maintenant = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
            if (expire != null && Convert.ToInt64(expire) < maintenant)
            {
                erreur = "Connexion expirée : utilisez Claude Code une fois";
                return 120;
            }

            var requete = (HttpWebRequest)WebRequest.Create("https://api.anthropic.com/api/oauth/usage");
            requete.Timeout = 15000;
            requete.UserAgent = "claude-usage-widget";
            requete.AllowAutoRedirect = false;   // le jeton ne doit partir que vers cette adresse
            requete.Headers["Authorization"] = "Bearer " + jeton;
            requete.Headers["anthropic-beta"] = "oauth-2025-04-20";

            object reponse;
            using (var r = requete.GetResponse())
            using (var lecteur = new StreamReader(r.GetResponseStream()))
                reponse = json.DeserializeObject(lecteur.ReadToEnd());

            string[,] noms = {
                { "five_hour", "Session (5 h)" },
                { "seven_day", "Semaine (tous modèles)" },
                { "seven_day_opus", "Semaine (Opus)" },
                { "seven_day_sonnet", "Semaine (Sonnet)" }
            };
            var liste = new List<Barre>();
            for (int i = 0; i < noms.GetLength(0); i++)
            {
                object v = Champ(reponse, noms[i, 0]);
                object pct = Champ(v, "utilization");
                if (pct == null) continue;
                liste.Add(new Barre {
                    Nom = noms[i, 1],
                    Pct = Convert.ToDouble(pct, CultureInfo.InvariantCulture),
                    Reset = Champ(v, "resets_at") as string
                });
            }
            releve = DateTime.Now;
            limites = liste;
            erreur = null;
        }
        catch (WebException e)
        {
            var r = e.Response as HttpWebResponse;
            int code = r == null ? 0 : (int)r.StatusCode;
            if (code == 429) { erreur = "Trop de requêtes, nouvel essai plus tard"; return 600; }
            erreur = code == 401 ? "Connexion refusée : utilisez Claude Code une fois" : "Serveur injoignable (" + code + ")";
        }
        catch (Exception)
        {
            erreur = "Lecture des limites impossible";
        }
        return 120;
    }

    static string Delai(string iso)
    {
        DateTimeOffset fin;
        if (!DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.None, out fin)) return "";
        TimeSpan d = fin - DateTimeOffset.Now;
        if (d.TotalSeconds <= 0) return "réinitialisation en cours";
        if (d.TotalDays >= 1) return string.Format("réinit. dans {0} j {1} h", d.Days, d.Hours);
        if (d.TotalHours >= 1) return string.Format("réinit. dans {0} h {1:00}", d.Hours, d.Minutes);
        return string.Format("réinit. dans {0} min", Math.Max(1, d.Minutes));
    }

    static Brush Couleur(string code)
    {
        return (Brush)new BrushConverter().ConvertFromString(code);
    }

    static TextBlock Texte(string texte, string couleur, double taille)
    {
        return new TextBlock { Text = texte, Foreground = Couleur(couleur), FontSize = taille };
    }

    static void Afficher(StackPanel barres, TextBlock message, TextBlock maj)
    {
        var liste = limites;
        if (liste != null)
        {
            barres.Children.Clear();
            foreach (var b in liste)
            {
                double pct = Math.Min(100, Math.Max(0, b.Pct));
                string couleur = pct >= 90 ? "#FFE5534B" : pct >= 70 ? "#FFE8B35A" : "#FFD97757";

                var titre = new DockPanel();
                var valeur = Texte(string.Format("{0:0} %", b.Pct), "#FFFFFFFF", 12);
                valeur.FontWeight = FontWeights.SemiBold;
                DockPanel.SetDock(valeur, Dock.Right);
                titre.Children.Add(valeur);
                titre.Children.Add(Texte(b.Nom, "#E6FFFFFF", 12));

                var reset = Texte(Delai(b.Reset), "#80FFFFFF", 10);
                reset.Margin = new Thickness(0, 0, 0, 8);

                barres.Children.Add(titre);
                barres.Children.Add(new ProgressBar {
                    Height = 6, Margin = new Thickness(0, 3, 0, 2), Value = pct,
                    BorderThickness = new Thickness(0),
                    Background = Couleur("#26FFFFFF"), Foreground = Couleur(couleur)
                });
                barres.Children.Add(reset);
            }
            maj.Text = string.Format("Limites relevées à {0:HH:mm:ss}", releve);
        }
        string e = erreur;
        message.Text = e ?? "";
        message.Visibility = e == null ? Visibility.Collapsed : Visibility.Visible;
    }

    // Seuils de notification, modifiables dans seuils.txt (relu à chaque fois).
    static readonly string FichierSeuils = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "seuils.txt");
    static readonly Dictionary<string, int> dejaSignale = new Dictionary<string, int>();

    static List<int> Seuils()
    {
        var seuils = new List<int>();
        try
        {
            if (File.Exists(FichierSeuils))
                foreach (var morceau in File.ReadAllText(FichierSeuils).Split(',', ';', ' ', '\r', '\n'))
                {
                    int s;
                    if (int.TryParse(morceau, out s) && s > 0 && s <= 100) seuils.Add(s);
                }
        }
        catch (Exception) { }
        if (seuils.Count == 0) seuils.AddRange(new[] { 50, 80, 95 });
        return seuils;
    }

    // Retourne le seuil à signaler, ou 0. Chaque seuil n'est signalé qu'une fois,
    // et redevient actif quand la consommation repasse dessous (réinitialisation).
    static int Franchi(string nom, double pct)
    {
        int niveau = 0;
        foreach (int s in Seuils())
            if (pct >= s && s > niveau) niveau = s;
        int avant;
        dejaSignale.TryGetValue(nom, out avant);
        dejaSignale[nom] = niveau;
        return niveau > avant ? niveau : 0;
    }

    static void Alerter(Forms.NotifyIcon zone)
    {
        var liste = limites;
        if (liste == null) return;
        var lignes = new List<string>();
        int plusHaut = 0;
        foreach (var b in liste)
        {
            int s = Franchi(b.Nom, b.Pct);
            if (s == 0) continue;
            plusHaut = Math.Max(plusHaut, s);
            lignes.Add(string.Format("{0} : {1:0} % ({2})", b.Nom, b.Pct, Delai(b.Reset)));
        }
        if (lignes.Count > 0)
            zone.ShowBalloonTip(10000, "Claude : seuil de " + plusHaut + " % atteint",
                string.Join("\n", lignes), plusHaut >= 80 ? Forms.ToolTipIcon.Warning : Forms.ToolTipIcon.Info);
    }

    static void Enregistrer(Window fenetre, string chemin)
    {
        fenetre.UpdateLayout();
        var image = new RenderTargetBitmap((int)(fenetre.ActualWidth * 2), (int)(fenetre.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
        image.Render(fenetre);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using (var sortie = File.Create(chemin)) png.Save(sortie);
    }

    [STAThread]
    static void Main(string[] args)
    {
        string capture = args.Length == 2 && args[0] == "--capture" ? args[1] : null;
        bool nouveau = true;
        Mutex unique = capture == null ? new Mutex(true, "ClaudeUsageWidget", out nouveau) : null;
        if (!nouveau) return;

        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

        var fenetre = (Window)XamlReader.Parse(Xaml);
        var barres = (StackPanel)fenetre.FindName("Barres");
        var message = (TextBlock)fenetre.FindName("Message");
        var maj = (TextBlock)fenetre.FindName("Maj");

        var fond = new Thread(() => { while (true) forcer.WaitOne(Relever() * 1000); });
        fond.IsBackground = true;
        fond.Start();

        // Position mémorisée (en bas à droite par défaut).
        string fichierPosition = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "position.txt");
        Rect zone = SystemParameters.WorkArea;
        fenetre.Left = zone.Right - 306;
        fenetre.Top = zone.Bottom - 220;
        try
        {
            if (File.Exists(fichierPosition))
            {
                string[] p = File.ReadAllText(fichierPosition).Split(';');
                double x = double.Parse(p[0], CultureInfo.InvariantCulture);
                double y = double.Parse(p[1], CultureInfo.InvariantCulture);
                double gauche = SystemParameters.VirtualScreenLeft, haut = SystemParameters.VirtualScreenTop;
                if (x >= gauche && x < gauche + SystemParameters.VirtualScreenWidth - 50 &&
                    y >= haut && y < haut + SystemParameters.VirtualScreenHeight - 50)
                {
                    fenetre.Left = x;
                    fenetre.Top = y;
                }
            }
        }
        catch (Exception) { }

        var menu = new ContextMenu();
        var actualiser = new MenuItem { Header = "Actualiser maintenant" };
        var dessus = new MenuItem { Header = "Toujours au premier plan", IsCheckable = true, IsChecked = true };
        var quitter = new MenuItem { Header = "Quitter" };
        actualiser.Click += (s, e) => forcer.Set();
        dessus.Click += (s, e) => fenetre.Topmost = dessus.IsChecked;
        quitter.Click += (s, e) => fenetre.Close();
        var reduire = new MenuItem { Header = "Réduire" };
        reduire.Click += (s, e) => fenetre.WindowState = WindowState.Minimized;
        ((Button)fenetre.FindName("Reduire")).Click += (s, e) => fenetre.WindowState = WindowState.Minimized;
        menu.Items.Add(actualiser);
        menu.Items.Add(reduire);
        // Icône près de l'horloge : elle porte les notifications.
        var zoneNotif = new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location),
            Text = "Conso Claude",
            Visible = capture == null
        };
        Action restaurer = () => { fenetre.WindowState = WindowState.Normal; fenetre.Activate(); };
        zoneNotif.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) restaurer(); };
        zoneNotif.BalloonTipClicked += (s, e) => restaurer();

        var modifier = new MenuItem { Header = "Modifier les seuils d'alerte..." };
        modifier.Click += (s, e) =>
        {
            try
            {
                if (!File.Exists(FichierSeuils)) File.WriteAllText(FichierSeuils, "50,80,95");
                System.Diagnostics.Process.Start("notepad.exe", "\"" + FichierSeuils + "\"");
            }
            catch (Exception) { }
        };
        var essai = new MenuItem { Header = "Tester la notification" };
        essai.Click += (s, e) => zoneNotif.ShowBalloonTip(10000, "Conso Claude",
            "Alertes aux seuils : " + string.Join(" %, ", Seuils()) + " %", Forms.ToolTipIcon.Info);

        menu.Items.Add(dessus);
        menu.Items.Add(modifier);
        menu.Items.Add(essai);
        menu.Items.Add(quitter);
        fenetre.ContextMenu = menu;

        ((Button)fenetre.FindName("Fermer")).Click += (s, e) => fenetre.Close();
        fenetre.MouseLeftButtonDown += (s, e) => fenetre.DragMove();

        int secondes = 0;
        var horloge = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        horloge.Tick += (s, e) =>
        {
            Afficher(barres, message, maj);
            if (capture == null) Alerter(zoneNotif);
            if (capture != null && (limites != null || erreur != null || ++secondes >= 30))
            {
                horloge.Stop();
                Enregistrer(fenetre, capture);
                fenetre.Close();
            }
        };
        horloge.Start();

        fenetre.Closing += (s, e) =>
        {
            horloge.Stop();
            // Réduite, la fenêtre a des coordonnées hors écran : on ne les enregistre pas.
            if (capture != null || fenetre.WindowState != WindowState.Normal) return;
            try
            {
                File.WriteAllText(fichierPosition, string.Format(CultureInfo.InvariantCulture, "{0};{1}", fenetre.Left, fenetre.Top));
            }
            catch (Exception) { }
        };

        new Application().Run(fenetre);
        zoneNotif.Dispose();
        GC.KeepAlive(unique);
    }
}
