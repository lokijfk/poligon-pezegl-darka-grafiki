using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;


namespace poligon_pezeglądarka_grafiki.View
{
    /// <summary>Okno edycji obrazu.</summary>
    public partial class EditWindow : Window
    {
        /// <summary>Inicjuje interfejs edytora.</summary>
        public EditWindow()
        {
            InitializeComponent();
        }

        /// <summary>Obsługuje załadowanie kontrolki obrazu.</summary>
        private void Image_Loaded(object sender, RoutedEventArgs e)
        {
            ImageToEdit.Height = PoleZarysu.ActualHeight;
            
            //CanwasToEdit.HorizontalAlignment = HorizontalAlignment.Center;
        }

        /// <summary>Wskazuje, czy model edytora potwierdził zapis obrazu.</summary>
        public bool isSaved => DataContext is ViewModel.EditWindowViewModel { IsSaved: true };

        #region Window

        /// <summary>Rejestruje obsługę komunikatów po utworzeniu uchwytu okna.</summary>
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            ((HwndSource)PresentationSource.FromVisual(this)).AddHook(HookProc);
        }

        /// <summary>Dopasowuje obszar maksymalizacji do obszaru roboczego monitora.</summary>
        public static IntPtr HookProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_GETMINMAXINFO)
            {
                // We need to tell the system what our size should be when maximized. Otherwise it will cover the whole screen,
                // including the task bar.
                MINMAXINFO mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
                //MINMAXINFO mmi = (MINMAXINFO)Marshal.PtrToStructure(lParam, typeof(MINMAXINFO));

                // Adjust the maximized size and position to fit the work area of the correct monitor
                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);

                if (monitor != IntPtr.Zero)
                {
                    MONITORINFO monitorInfo = new MONITORINFO();
                    monitorInfo.cbSize = Marshal.SizeOf<MONITORINFO>();
                    _ = GetMonitorInfo(monitor, ref monitorInfo);
                    RECT rcWorkArea = monitorInfo.rcWork;
                    RECT rcMonitorArea = monitorInfo.rcMonitor;
                    mmi.ptMaxPosition.X = Math.Abs(rcWorkArea.Left - rcMonitorArea.Left);
                    mmi.ptMaxPosition.Y = Math.Abs(rcWorkArea.Top - rcMonitorArea.Top);
                    mmi.ptMaxSize.X = Math.Abs(rcWorkArea.Right - rcWorkArea.Left);
                    mmi.ptMaxSize.Y = Math.Abs(rcWorkArea.Bottom - rcWorkArea.Top);
                }

                Marshal.StructureToPtr(mmi, lParam, true);
            }

            return IntPtr.Zero;
        }

        /// <summary>Komunikat Windows żądający ograniczeń rozmiaru i położenia okna.</summary>
        private const int WM_GETMINMAXINFO = 0x0024;

        /// <summary>Flaga wyboru najbliższego monitora dla okna poza ekranem.</summary>
        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

        /// <summary>Pobiera uchwyt monitora dla okna.</summary>
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr handle, uint flags);

        /// <summary>Odczytuje wymiary monitora i jego obszaru roboczego.</summary>
        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        /// <summary>Prostokąt w układzie współrzędnych systemu Windows.</summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT(int left, int top, int right, int bottom)
        {
            /// <summary>Współrzędna lewej krawędzi.</summary>
            public int Left = left;
            /// <summary>Współrzędna górnej krawędzi.</summary>
            public int Top = top;
            /// <summary>Współrzędna prawej krawędzi.</summary>
            public int Right = right;
            /// <summary>Współrzędna dolnej krawędzi.</summary>
            public int Bottom = bottom;
        }

        /// <summary>Dane monitora przekazywane przez interfejs Win32.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO
        {
            /// <summary>Rozmiar struktury w bajtach.</summary>
            public int cbSize;
            /// <summary>Granice całego monitora.</summary>
            public RECT rcMonitor;
            /// <summary>Obszar dostępny po uwzględnieniu paska zadań.</summary>
            public RECT rcWork;
            /// <summary>Flagi monitora, w tym oznaczenie monitora głównego.</summary>
            public uint dwFlags;
        }

        /// <summary>Para współrzędnych lub wymiarów używana przez Win32.</summary>
        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public struct POINT(int x, int y)
        {
            /// <summary>Składowa pozioma.</summary>
            public int X = x;
            /// <summary>Składowa pionowa.</summary>
            public int Y = y;
        }

        /// <summary>Ograniczenia rozmiaru i położenia okna systemowego.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct MINMAXINFO
        {
            /// <summary>Pole zarezerwowane przez system.</summary>
            public POINT ptReserved;
            /// <summary>Wymiary zmaksymalizowanego okna.</summary>
            public POINT ptMaxSize;
            /// <summary>Położenie zmaksymalizowanego okna.</summary>
            public POINT ptMaxPosition;
            /// <summary>Minimalny rozmiar przy przeciąganiu krawędzi.</summary>
            public POINT ptMinTrackSize;
            /// <summary>Maksymalny rozmiar przy przeciąganiu krawędzi.</summary>
            public POINT ptMaxTrackSize;
        }

        #endregion Window


    }
}
