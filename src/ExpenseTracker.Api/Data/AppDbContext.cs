using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Data;

/// <summary>
/// Maps to the existing tables in the shared Neon database. The schema is owned by ControlGastos
/// (Drizzle, db/schema.ts): this app has no migrations, so schema changes are made there first and
/// then mirrored here. The entry_type and frequency PostgreSQL enums are mapped in Program.cs.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<AppSettings> Settings => Set<AppSettings>();
    public DbSet<RecurringExpense> RecurringExpenses => Set<RecurringExpense>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Expense>(e =>
        {
            e.ToTable("expenses");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Category).HasColumnName("category");
            e.Property(x => x.Price).HasColumnName("price").HasPrecision(10, 2);
            e.Property(x => x.Date).HasColumnName("date");
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.EntryType).HasColumnName("entry_type");
            e.Property(x => x.WeekStart).HasColumnName("week_start");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
        });

        model.Entity<AppSettings>(e =>
        {
            e.ToTable("settings");
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.WeeklyBudget).HasColumnName("weekly_budget").HasPrecision(10, 2);
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        });

        model.Entity<RecurringExpense>(e =>
        {
            e.ToTable("recurring_expenses");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Name).HasColumnName("name");
            e.Property(x => x.Amount).HasColumnName("amount").HasPrecision(10, 2);
            e.Property(x => x.Frequency).HasColumnName("frequency");
            e.Property(x => x.Category).HasColumnName("category");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.MatchText).HasColumnName("match_text");
        });
    }
}
