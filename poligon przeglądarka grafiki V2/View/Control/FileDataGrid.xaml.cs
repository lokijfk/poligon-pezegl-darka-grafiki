using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace poligon_pezeglądarka_grafiki.View.Control
{
    /// <summary>Widok plików w tabeli.</summary>
    public partial class FileDataGrid : UserControl
    {
        /// <summary>Inicjuje kolumny i powiązania tabeli.</summary>
        public FileDataGrid()
        {
            InitializeComponent();
        }

        /// <summary>Punkt obsługi dwukrotnego kliknięcia w tabeli.</summary>
        private void DataGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {

        }
    }
}
