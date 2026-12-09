using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<AppSettings> Settings => Set<AppSettings>();
    public DbSet<RecurringExpense> RecurringExpenses => Set<RecurringExpense>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Expense>(e =>
        {
            e.Property(x => x.Category).HasMaxLength(50);
            e.Property(x => x.Price).HasPrecision(10, 2);
            e.Property(x => x.Description).HasMaxLength(300);
            e.Property(x => x.EntryType).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => x.WeekStart);
            e.HasIndex(x => x.Date);
            e.HasIndex(x => x.CreatedAt);
        });

        model.Entity<AppSettings>(e =>
        {
            e.ToTable("Settings");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.WeeklyBudget).HasPrecision(10, 2);
        });

        model.Entity<RecurringExpense>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Amount).HasPrecision(10, 2);
            e.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Category).HasMaxLength(50);
        });
    }
}
