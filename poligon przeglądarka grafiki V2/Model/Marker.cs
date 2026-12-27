using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace poligon_pezeglądarka_grafiki.Model
{
    /// <summary>Stan ładowania listy zdjęć.</summary>
    public enum Marker
    {
        //Null,//?? miałem na to pomysł ale nie pamiętam o co chodziło, miało to być uniwersalne też do wywołania
        /// <summary>Można pobrać następną stronę.</summary>
        Unlock,//0
        /// <summary>Trwa ładowanie zdjęć.</summary>
        Lock,//1
        /// <summary>Brak kolejnej strony do pobrania.</summary>
        End,//2
        /// <summary>Oznaczenie trybu pełnego rozmiaru.</summary>
        FullSize//3
    }
}
