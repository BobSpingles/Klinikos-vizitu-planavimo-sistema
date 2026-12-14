using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Services;

namespace ClinicScheduler.Console;

/// <summary>Scripted walkthrough for the live defence: normal case, conflicts, error, weekend doctor, tenant isolation.</summary>
internal static class DemoRunner
{
    public static void Run(IClinicDataStore store, IClock clock)
    {
        var monday = NextMonday(clock.Now);
        var ten = monday.AddHours(10);

        var clinic1 = new BookingService(1, store, clock);
        var clinic2 = new BookingService(2, store, clock);

        Step("1. Įprastas atvejis (1 klinika): konsultacija pas Petrą Petraitį");
        var first = clinic1.Book(new BookingRequest("Jonas Kazlauskas", "CONSULT", ten, 101));
        ResultPrinter.Print(first);

        Step("2. Konfliktas (1 klinika): tas pats gydytojas, tas pats laikas, kitas pacientas");
        ResultPrinter.Print(clinic1.Book(new BookingRequest("Eglė Stonkutė", "CONSULT", ten, 101)));

        Step("3. Konfliktas: vizitas netelpa į darbo laiką (Petras dirba 09:00-17:00)");
        ResultPrinter.Print(clinic1.Book(new BookingRequest("Eglė Stonkutė", "CONSULT", monday.AddHours(16).AddMinutes(45), 101)));

        Step("4. Konfliktas: Petras šeštadienį nedirba, pasiūlomi artimiausi laikai");
        var saturday = monday.AddDays(5).AddHours(11);
        ResultPrinter.Print(clinic1.Book(new BookingRequest("Eglė Stonkutė", "CONSULT", saturday, 101)));

        Step("5. Savaitgalis: Arturas Vožtuvas dirba ir šeštadienį");
        ResultPrinter.Print(clinic1.Book(new BookingRequest("Eglė Stonkutė", "CONSULT", saturday, 102)));

        Step("6. Klaida: nežinoma procedūra ir nežinomas gydytojas");
        ResultPrinter.Print(clinic1.Book(new BookingRequest("Gitanas Nausėda", "AKIU_ISEMIMAS", ten, 999)));

        Step("7. Klientų atskyrimas: 2 klinika nemato 1 klinikos vizitų");
        System.Console.WriteLine("2 klinikos tvarkaraštis tą dieną:");
        ResultPrinter.PrintSchedule(clinic2.GetSchedule(monday));

        Step("8. Klientų atskyrimas: 2 klinika bando atšaukti 1 klinikos vizitą");
        var cancel = clinic2.Cancel(first.Appointment!.Id);
        System.Console.WriteLine(cancel.Success ? "ATŠAUKTA (tai būtų klaida!)" : $"KLAIDA       {cancel.Error}");

        Step("9. Klientų atskyrimas: 2 klinika bando registruoti pas 1 klinikos gydytoją (ID 101)");
        ResultPrinter.Print(clinic2.Book(new BookingRequest("Jonas Kazlauskas", "CONSULT", ten, 101)));

        Step("10. Tas pats laikas 2 klinikos gydytojui (ID 201) yra laisvas");
        ResultPrinter.Print(clinic2.Book(new BookingRequest("Jonas Kazlauskas", "CONSULT", ten, 201)));

        Step("1 klinikos būsimi vizitai:");
        ResultPrinter.PrintUpcoming(clinic1.GetUpcoming());
        System.Console.WriteLine();
        System.Console.WriteLine("2 klinikos būsimi vizitai:");
        ResultPrinter.PrintUpcoming(clinic2.GetUpcoming());
    }

    private static void Step(string title)
    {
        System.Console.WriteLine();
        System.Console.WriteLine($"--- {title}");
    }

    /// <summary>First Monday strictly after <paramref name="now"/>'s date (so the demo date is always in the future).</summary>
    private static DateTime NextMonday(DateTime now)
    {
        var day = now.Date.AddDays(1);
        while (day.DayOfWeek != DayOfWeek.Monday)
        {
            day = day.AddDays(1);
        }

        return day;
    }
}
