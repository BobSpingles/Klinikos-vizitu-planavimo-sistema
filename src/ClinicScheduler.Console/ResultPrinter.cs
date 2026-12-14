using ClinicScheduler.Core.Models;
using ClinicScheduler.Core.Services;

namespace ClinicScheduler.Console;

/// <summary>Presentation only: turns service results into Lithuanian console text.</summary>
internal static class ResultPrinter
{
    private static readonly string[] MonthNames =
    {
        "sausis", "vasaris", "kovas", "balandis", "gegužė", "birželis",
        "liepa", "rugpjūtis", "rugsėjis", "spalis", "lapkritis", "gruodis",
    };

    private static readonly DayOfWeek[] WeekOrder =
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    };

    public static string DayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Pr",
        DayOfWeek.Tuesday => "An",
        DayOfWeek.Wednesday => "Tr",
        DayOfWeek.Thursday => "Kt",
        DayOfWeek.Friday => "Pn",
        DayOfWeek.Saturday => "Št",
        DayOfWeek.Sunday => "Sk",
        _ => "",
    };

    /// <summary>Working days in week order, e.g. "Pr, An, Tr, Kt, Pn, Št".</summary>
    public static string FormatDays(IReadOnlyCollection<DayOfWeek> days) =>
        string.Join(", ", WeekOrder.Where(d => days.Contains(d)).Select(DayName));

    public static string Format(SlotOption s) =>
        $"{s.Start:yyyy-MM-dd} ({DayName(s.Start.DayOfWeek)}) {s.Start:HH:mm}-{s.End:HH:mm} | {s.DoctorName} | {s.RoomName}";

    public static void Print(BookingResult result, bool showAlternatives = true)
    {
        switch (result.Status)
        {
            case BookingStatus.Confirmed:
            {
                var appointment = result.Appointment!;
                var slot = result.Slot!;
                System.Console.WriteLine(
                    $"PATVIRTINTA  Nr. {appointment.Id} | {appointment.PatientName} | {slot.ProcedureName} | {Format(slot)}");
                break;
            }

            case BookingStatus.Conflict:
            {
                System.Console.WriteLine($"KONFLIKTAS   {result.Errors[0]}");
                if (result.Alternatives.Count == 0)
                {
                    System.Console.WriteLine("             Per artimiausias 14 dienų laisvų laikų nerasta.");
                    break;
                }

                if (showAlternatives)
                {
                    System.Console.WriteLine("             Artimiausi laisvi laikai:");
                    for (var i = 0; i < result.Alternatives.Count; i++)
                    {
                        System.Console.WriteLine($"             {i + 1}) {Format(result.Alternatives[i])}");
                    }
                }

                break;
            }

            default:
            {
                System.Console.WriteLine("KLAIDA       Užklausa atmesta:");
                foreach (var error in result.Errors)
                {
                    System.Console.WriteLine($"             - {error}");
                }

                break;
            }
        }
    }

    /// <summary>One day's appointments (used by the demo).</summary>
    public static void PrintSchedule(IReadOnlyList<ScheduleEntry> entries)
    {
        if (entries.Count == 0)
        {
            System.Console.WriteLine("  (rezervacijų nėra)");
            return;
        }

        foreach (var e in entries)
        {
            System.Console.WriteLine(
                $"  Nr. {e.AppointmentId} {e.Start:HH:mm}-{e.End:HH:mm} | {e.PatientName} | {e.ProcedureName} | {e.DoctorName} | {e.RoomName}");
        }
    }

    /// <summary>
    /// Upcoming appointments, earliest first, numbered 1..n and grouped by month.
    /// Months without appointments are not shown.
    /// </summary>
    public static void PrintUpcoming(IReadOnlyList<ScheduleEntry> entries)
    {
        if (entries.Count == 0)
        {
            System.Console.WriteLine("Būsimų rezervacijų nėra.");
            return;
        }

        var lastYear = 0;
        var lastMonth = 0;
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (e.Start.Year != lastYear || e.Start.Month != lastMonth)
            {
                lastYear = e.Start.Year;
                lastMonth = e.Start.Month;
                System.Console.WriteLine();
                System.Console.WriteLine($"{lastYear} m. {MonthNames[lastMonth - 1]}");
            }

            System.Console.WriteLine(
                $"  {i + 1}) {e.Start:yyyy-MM-dd} ({DayName(e.Start.DayOfWeek)}) {e.Start:HH:mm}-{e.End:HH:mm} | {e.PatientName} | {e.ProcedureName} | {e.DoctorName} | {e.RoomName}");
        }
    }
}
