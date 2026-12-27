using Microsoft.Win32;
using poligon_pezeglądarka_grafiki.Model;
using poligon_pezeglądarka_grafiki.ViewModel;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;


namespace poligon_pezeglądarka_grafiki.View.Control;

/// <summary>Widok plików w postaci listy.</summary>
public partial class FileList : UserControl
{
    /// <summary>Tytuł listy plików.</summary>
    public string Title { get; set; } = "File List Control";
    /// <summary>Inicjuje kontrolki listy.</summary>
    public FileList()
    {
        //Debug.WriteLine("-- jest: FileList");
        //DataContext = new MainWindowViewModel();
        InitializeComponent();
    }

    /// <summary>Otwiera podgląd zdjęcia wybranego na liście.</summary>
    private void ListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (((ListView)sender).SelectedItem is Photo photo)
        {
            ViewWindow viewWindow = new ViewWindow { DataContext = new ViewWindowViewModel(photo.Path) };
            viewWindow.Show();
        }
    }

    /// <summary>Punkt obsługi polecenia zmiany nazwy.</summary>
    private void MenuItem_Rename(object sender, RoutedEventArgs e)
    {

    }
}
