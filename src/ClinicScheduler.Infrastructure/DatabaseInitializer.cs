using ClinicScheduler.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace ClinicScheduler.Infrastructure;

/// <summary>Creates the schema, the anti-double-booking constraints and the demo data (idempotent).</summary>
public static class DatabaseInitializer
{
    // Half-open ranges [Start, End): back-to-back visits are allowed, overlapping ones are rejected by
    // PostgreSQL itself - even when two API processes insert at the same moment.
    private const string ConstraintsSql = """
        CREATE EXTENSION IF NOT EXISTS btree_gist;

        DO $$
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ex_appointments_doctor_no_overlap') THEN
                ALTER TABLE "Appointments" ADD CONSTRAINT ex_appointments_doctor_no_overlap
                    EXCLUDE USING gist ("DoctorId" WITH =, tsrange("Start", "End") WITH &&);
            END IF;
            IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ex_appointments_room_no_overlap') THEN
                ALTER TABLE "Appointments" ADD CONSTRAINT ex_appointments_room_no_overlap
                    EXCLUDE USING gist ("RoomId" WITH =, tsrange("Start", "End") WITH &&);
            END IF;
        END
        $$;
        """;

    public static void Initialize(ClinicDbContext db)
    {
        db.Database.EnsureCreated();
        db.Database.ExecuteSqlRaw(ConstraintsSql);

        if (db.Clinics.Any())
        {
            return;
        }

        var seed = SampleData.Build();
        db.Clinics.AddRange(seed.Clinics);
        db.Procedures.AddRange(seed.Procedures);
        db.Doctors.AddRange(seed.Doctors);
        db.Rooms.AddRange(seed.Rooms);
        db.Users.AddRange(SampleData.CreateUsers().Select(u => u with { Email = u.Email.ToLowerInvariant() }));
        db.SaveChanges();
    }
}
