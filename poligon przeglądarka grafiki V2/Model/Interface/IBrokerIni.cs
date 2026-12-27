using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace poligon_pezeglądarka_grafiki.Model.Interface;
/// <summary>Kontrakt dostępu do konfiguracji INI.</summary>
interface IBrokerIni
{
    /// <summary>Udostępnia obiekt konfiguracji.</summary>
    static abstract BrokerIni GetBroker();
}
