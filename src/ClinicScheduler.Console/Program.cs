using System.Globalization;
using System.Text;
using ClinicScheduler.Console;
using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Data;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
System.Console.OutputEncoding = Encoding.UTF8;

var store = SampleData.CreateStore();
var clock = new SystemClock();

if (args.Contains("--demo"))
{
    DemoRunner.Run(store, clock);
    return;
}

new ConsoleApp(store, clock).Run();
