
//using poligon_pezeglądarka_grafiki.Help;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Resources;


namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Ekran powitalny aplikacji.</summary>
public partial class Welcome : UserControl
{
    /// <summary>Inicjuje ekran powitalny.</summary>
    public Welcome()
    {
        InitializeComponent();

    }

    /// <summary>Otwiera odnośnik w aplikacji skojarzonej przez system.</summary>
    private void Hyperlink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        //System.Diagnostics.Process.Start(e.Uri.AbsoluteUri);
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    //public string Wersion => GetVersion();

    //private string GetVersion()
    //{
    //    var assembly = Assembly.GetExecutingAssembly();
    //    var versionAttribute = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
    //    return versionAttribute?.InformationalVersion ?? "Unknown Version";

    //    //$"Wersja:" + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString()
    //}
}
