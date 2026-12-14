namespace ClinicScheduler.Core.Services;

/// <summary>All user-facing texts of the booking module in one place (Lithuanian).</summary>
public static class Messages
{
    public const string PatientNameRequired = "Būtina nurodyti paciento vardą ir pavardę.";
    public const string PastTime = "Vizito laikas yra praeityje.";
    public const string OutsideWorkingHours = "Vizitas netelpa į gydytojo darbo laiką.";
    public const string DoctorBusy = "Gydytojas tuo metu jau užimtas.";
    public const string AllDoctorsBusy = "Visi tinkami gydytojai tuo metu jau užimti.";
    public const string NoFreeRoom = "Tuo metu nėra laisvo tinkamo kabineto.";
    public const string SlotJustTaken = "Šį laiką ką tik užėmė kita užklausa.";
    public const string InvalidMaxDays = "Dienų skaičius turi būti nuo 1 iki 365.";
    public const string InvalidCredentials = "Neteisingas el. paštas arba slaptažodis.";

    public static string TooFarAhead(int days) =>
        $"Vizitą galima registruoti ne daugiau kaip {days} d. į priekį.";

    public static string UnknownProcedure(string code) => $"Nežinoma procedūra '{code}'.";

    public static string UnknownDoctor(int doctorId) => $"Nežinomas gydytojo ID {doctorId}.";

    public static string DoctorDoesNotPerform(string doctor, string procedure) =>
        $"Gydytojas {doctor} neatlieka procedūros '{procedure}'.";

    public static string NoDoctorForProcedure(string procedure) =>
        $"Šioje klinikoje nėra gydytojo, atliekančio procedūrą '{procedure}'.";

    public static string AppointmentNotFound(int appointmentId) => $"Vizitas Nr. {appointmentId} nerastas.";
}
