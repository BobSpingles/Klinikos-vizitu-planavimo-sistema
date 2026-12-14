using System.Globalization;
using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Models;
using ClinicScheduler.Core.Services;

namespace ClinicScheduler.Console;

/// <summary>Interactive Lithuanian menu. Contains no booking rules - it only reads input and calls <see cref="BookingService"/>.</summary>
internal sealed class ConsoleApp
{
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm";
    private const string InvalidChoice = "Neteisingas pasirinkimas, bandykite dar kartą.";

    private readonly IClinicDataStore _store;
    private readonly IClock _clock;
    private Clinic _clinic;
    private BookingService _service;

    public ConsoleApp(IClinicDataStore store, IClock clock)
    {
        _store = store;
        _clock = clock;
        _clinic = ChooseClinic();
        _service = new BookingService(_clinic.Id, _store, _clock);
    }

    public void Run()
    {
        while (true)
        {
            System.Console.WriteLine();
            System.Console.WriteLine($"=== {_clinic.Name} ===");
            System.Console.WriteLine("1) Registruoti vizitą");
            System.Console.WriteLine("2) Peržiūrėti tvarkaraštį");
            System.Console.WriteLine("3) Atšaukti vizitą");
            System.Console.WriteLine("4) Rodyti gydytojus ir procedūras");
            System.Console.WriteLine("5) Pakeisti kliniką");
            System.Console.WriteLine("0) Išeiti");

            var choice = Prompt("> ");
            if (choice is null)
            {
                return;
            }

            switch (choice.Trim())
            {
                case "1": Book(); break;
                case "2": ViewSchedule(); break;
                case "3": Cancel(); break;
                case "4": ShowCatalog(); break;
                case "5":
                    _clinic = ChooseClinic();
                    _service = new BookingService(_clinic.Id, _store, _clock);
                    break;
                case "0": return;
                default: System.Console.WriteLine("Nežinomas pasirinkimas."); break;
            }
        }
    }

    // ---------- 1) book ----------

    private void Book()
    {
        var firstName = ReadRequired("Vardas: ");
        if (firstName is null)
        {
            return;
        }

        var lastName = ReadRequired("Pavardė: ");
        if (lastName is null)
        {
            return;
        }

        var patient = $"{firstName} {lastName}";

        var procedures = _store.GetProcedures(_clinic.Id);
        var procedureIndex = Choose("Pasirinkite procedūrą:", procedures.Select(p => p.Name).ToList());
        if (procedureIndex is null)
        {
            return;
        }

        var procedure = procedures[procedureIndex.Value];

        var doctors = _store.GetDoctors(_clinic.Id).Where(d => d.Performs(procedure.Code)).ToList();
        if (doctors.Count == 0)
        {
            System.Console.WriteLine($"KLAIDA       {Messages.NoDoctorForProcedure(procedure.Name)}");
            return;
        }

        int? doctorId = null;
        var doctorIndex = Choose(
            "Pasirinkite gydytoją:",
            doctors.Select(DescribeDoctor).ToList(),
            "Praleisti (tinka bet kuris gydytojas)");
        if (doctorIndex is null)
        {
            return;
        }

        if (doctorIndex.Value >= 0)
        {
            doctorId = doctors[doctorIndex.Value].Id;
        }

        var nearest = _service.FindNearestSlot(procedure.Code, doctorId);
        if (nearest is not null)
        {
            var timeIndex = Choose(
                "Pasirinkite laiką:",
                new List<string>
                {
                    $"Artimiausias laisvas laikas: {ResultPrinter.Format(nearest)}",
                    "Pasirinkti savo datą ir laiką",
                });
            if (timeIndex is null)
            {
                return;
            }

            if (timeIndex.Value == 0)
            {
                SubmitBooking(new BookingRequest(patient, procedure.Code, nearest.Start, nearest.DoctorId));
                return;
            }
        }
        else
        {
            System.Console.WriteLine("Artimiausių 14 dienų laisvų laikų nerasta. Pasirinkite savo datą.");
        }

        var start = ReadDateTime();
        if (start is null)
        {
            return;
        }

        SubmitBooking(new BookingRequest(patient, procedure.Code, start.Value, doctorId));
    }

    /// <summary>Books; on a conflict lets the user pick one of the offered alternatives (or go back).</summary>
    private void SubmitBooking(BookingRequest request)
    {
        while (true)
        {
            var result = _service.Book(request);
            ResultPrinter.Print(result, showAlternatives: false);

            if (result.Status != BookingStatus.Conflict || result.Alternatives.Count == 0)
            {
                return;
            }

            var choice = Choose(
                "Pasirinkite alternatyvą:",
                result.Alternatives.Select(ResultPrinter.Format).ToList(),
                "Grįžti į meniu");
            if (choice is null || choice.Value < 0)
            {
                return;
            }

            var alternative = result.Alternatives[choice.Value];
            request = request with { Start = alternative.Start, DoctorId = alternative.DoctorId };
        }
    }

    // ---------- 2) schedule ----------

    private void ViewSchedule()
    {
        ResultPrinter.PrintUpcoming(_service.GetUpcoming());
    }

    // ---------- 3) cancel ----------

    private void Cancel()
    {
        var entries = _service.GetUpcoming();
        if (entries.Count == 0)
        {
            System.Console.WriteLine("Būsimų rezervacijų nėra.");
            return;
        }

        ResultPrinter.PrintUpcoming(entries);
        System.Console.WriteLine();

        while (true)
        {
            var input = Prompt($"Kurį vizitą atšaukti? (1-{entries.Count}, 0 - grįžti į meniu): ");
            if (input is null)
            {
                return;
            }

            if (int.TryParse(input.Trim(), out var number))
            {
                if (number == 0)
                {
                    return;
                }

                if (number >= 1 && number <= entries.Count)
                {
                    var entry = entries[number - 1];
                    var result = _service.Cancel(entry.AppointmentId);
                    System.Console.WriteLine(result.Success
                        ? $"ATŠAUKTA     {entry.Start:yyyy-MM-dd HH:mm} | {entry.PatientName} | {entry.ProcedureName}"
                        : $"KLAIDA       {result.Error}");
                    return;
                }
            }

            System.Console.WriteLine(InvalidChoice);
        }
    }

    // ---------- 4) catalog ----------

    private void ShowCatalog()
    {
        var procedures = _store.GetProcedures(_clinic.Id);

        System.Console.WriteLine("Gydytojai:");
        foreach (var d in _store.GetDoctors(_clinic.Id))
        {
            System.Console.WriteLine($"  {d.Id}) {DescribeDoctor(d)} | {ProcedureNames(procedures, d.ProcedureCodes)}");
        }

        System.Console.WriteLine("Kabinetai:");
        foreach (var r in _store.GetRooms(_clinic.Id))
        {
            System.Console.WriteLine($"  {r.Id}) {r.Name} | {ProcedureNames(procedures, r.ProcedureCodes)}");
        }

        System.Console.WriteLine("Procedūros:");
        foreach (var p in procedures)
        {
            System.Console.WriteLine($"  - {p.Name}");
        }
    }

    // ---------- helpers ----------

    private static string DescribeDoctor(Doctor d) =>
        $"{d.Name} | {ResultPrinter.FormatDays(d.WorkDays)} {d.WorkStart:hh\\:mm}-{d.WorkEnd:hh\\:mm}";

    private static string ProcedureNames(IReadOnlyList<Procedure> procedures, IReadOnlyCollection<string> codes) =>
        string.Join(", ", procedures
            .Where(p => codes.Any(c => string.Equals(c, p.Code, StringComparison.OrdinalIgnoreCase)))
            .Select(p => p.Name));

    private Clinic ChooseClinic()
    {
        var clinics = _store.GetClinics();
        var index = Choose("Pasirinkite kliniką:", clinics.Select(c => c.Name).ToList());
        if (index is null)
        {
            Environment.Exit(0);
        }

        return clinics[index.Value];
    }

    /// <summary>
    /// Shows a numbered list 1..n (plus an optional "0) label" entry) and returns the chosen
    /// zero-based index, -1 for the 0 entry, or null when input ended.
    /// </summary>
    private static int? Choose(string title, IReadOnlyList<string> options, string? zeroLabel = null)
    {
        System.Console.WriteLine(title);
        for (var i = 0; i < options.Count; i++)
        {
            System.Console.WriteLine($"  {i + 1}) {options[i]}");
        }

        if (zeroLabel is not null)
        {
            System.Console.WriteLine($"  0) {zeroLabel}");
        }

        while (true)
        {
            var input = Prompt("> ");
            if (input is null)
            {
                return null;
            }

            if (int.TryParse(input.Trim(), out var number))
            {
                if (number >= 1 && number <= options.Count)
                {
                    return number - 1;
                }

                if (number == 0 && zeroLabel is not null)
                {
                    return -1;
                }
            }

            System.Console.WriteLine(InvalidChoice);
        }
    }

    private static string? ReadRequired(string label)
    {
        while (true)
        {
            var input = Prompt(label);
            if (input is null)
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(input))
            {
                return input.Trim();
            }

            System.Console.WriteLine("Laukas negali būti tuščias.");
        }
    }

    private static DateTime? ReadDateTime()
    {
        while (true)
        {
            var input = Prompt($"Vizito pradžia ({DateTimeFormat}; Enter - grįžti į meniu): ");
            if (input is null || input.Trim().Length == 0)
            {
                return null;
            }

            if (DateTime.TryParseExact(input.Trim(), DateTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
            {
                return value;
            }

            System.Console.WriteLine($"KLAIDA       '{input.Trim()}' nėra teisinga data ir laikas. Formatas: {DateTimeFormat}.");
        }
    }

    private static string? Prompt(string label)
    {
        System.Console.Write(label);
        return System.Console.ReadLine();
    }
}
