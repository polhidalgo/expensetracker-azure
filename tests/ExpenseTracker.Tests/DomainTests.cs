using System.Text.Json;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Domain;

namespace ExpenseTracker.Tests;

public class AmountParserTests
{
    [Theory]
    [InlineData("A$45.80", 45.80)]
    [InlineData("$1,234.50", 1234.50)]
    [InlineData("12,50 A$", 12.50)]
    [InlineData("1.234,50 €", 1234.50)]
    [InlineData("1,234", 1234)]
    [InlineData("$4.5", 4.5)]
    [InlineData("AUD 7", 7)]
    public void Parses_text_amounts(string input, double expected) =>
        Assert.Equal((decimal)expected, AmountParser.Parse(input));

    [Theory]
    [InlineData("0.0")]
    [InlineData("-12")]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("$12,000.00")]
    public void Rejects_invalid_text(string input) => Assert.Null(AmountParser.Parse(input));

    [Fact]
    public void Parses_json_numbers_and_strings()
    {
        Assert.Equal(45.8m, AmountParser.Parse(JsonDocument.Parse("45.8").RootElement));
        Assert.Equal(45.8m, AmountParser.Parse(JsonDocument.Parse("\"A$45.80\"").RootElement));
        Assert.Null(AmountParser.Parse(JsonDocument.Parse("null").RootElement));
        Assert.Null(AmountParser.Parse(null));
        Assert.Null(AmountParser.Parse(0m));
    }
}

public class MerchantMatcherTests
{
    [Theory]
    [InlineData("Hill Station Cafe & Restaurant", "Hill Station Cafe", true)]
    [InlineData("Hill Station Cafe & Restaurant", "HILL STATION CAFE & SPRING HILL QLDAU", true)]
    [InlineData("Woolworths Toowong", "Woolworths", true)]
    [InlineData("McDonald's", "MCDONALDS WEST END", true)]
    [InlineData("UBER *EATS", "Uber Eats", true)]
    [InlineData("7-Eleven", "7 ELEVEN SPRING HILL", true)]
    [InlineData("Starbucks", "Starbucks Coffee", true)]
    [InlineData("Apple Pay", "Coles", true)]
    [InlineData("Coles Express", "Woolworths", false)]
    [InlineData("Hill Station Cafe", "Kiosk Cafe", false)]
    [InlineData("Bean Cafe", "Bean Bar", true)]
    [InlineData("Coffee Club", "Merlo Coffee", false)]
    [InlineData("Hill Station Cafe & Restaurant", "Coles Spring Hill", false)]
    [InlineData("Woolworths Metro", "WOOLWORTHS 1234 SPRING HILL", true)]
    [InlineData("SQ *HILL STATION CAFE", "Hill Station Cafe & Restaurant", true)]
    [InlineData("The Coffee Club", "COFFEE CLUB SPRING HILL", true)]
    [InlineData("Guzman y Gomez", "GUZMAN Y GOMEZ WEST END", true)]
    [InlineData("Café Olé", "CAFE OLE", true)]
    public void Matches_merchant_names(string a, string b, bool expected) =>
        Assert.Equal(expected, MerchantMatcher.SameMerchant(a, b));
}

public class BrisbaneClockTests
{
    [Theory]
    [InlineData("2026-12-07", "2026-12-07")] // Monday
    [InlineData("2026-12-09", "2026-12-07")] // Wednesday
    [InlineData("2026-12-13", "2026-12-07")] // Sunday
    [InlineData("2026-12-14", "2026-12-14")] // next Monday
    public void Monday_of_week(string date, string monday) =>
        Assert.Equal(DateOnly.Parse(monday), BrisbaneClock.GetMonday(DateOnly.Parse(date)));

    [Fact]
    public void Today_is_Brisbane_date_not_UTC()
    {
        // 23:30 UTC on the 8th is 09:30 on the 9th in Brisbane
        var clock = new BrisbaneClock(new FakeTime(new DateTimeOffset(2026, 12, 8, 23, 30, 0, TimeSpan.Zero)));
        Assert.Equal(new DateOnly(2026, 12, 9), clock.Today);
    }

    [Fact]
    public void Week_starts_on_Brisbane_Monday_morning()
    {
        // Monday 14 Dec 09:30 in Brisbane is still Sunday 13 Dec in UTC
        var clock = new BrisbaneClock(new FakeTime(new DateTimeOffset(2026, 12, 13, 23, 30, 0, TimeSpan.Zero)));
        Assert.Equal(new DateOnly(2026, 12, 14), clock.CurrentWeekStart);
    }
}

public class BudgetMathTests
{
    [Fact]
    public void Amortizes_recurring_expenses()
    {
        var biweekly = new RecurringExpense { Name = "Gym", Amount = 40m, Frequency = Frequency.Biweekly };
        var monthly = new RecurringExpense { Name = "Rent", Amount = 520m, Frequency = Frequency.Monthly };

        Assert.Equal(20m, BudgetMath.Weekly(biweekly));
        Assert.Equal(120m, BudgetMath.Weekly(monthly));
        Assert.Equal(80m, BudgetMath.Monthly(biweekly));
        Assert.Equal(520m, BudgetMath.Monthly(monthly));
        Assert.Equal(2600m, BudgetMath.MonthlyBudget(600m));
    }
}

public class RecurringMatcherTests
{
    [Theory]
    [InlineData("Internet", 95, "Superloop", 95, "Superloop", "PayTo SUPERLOOP broadband Pty Ltd 0123456", true)]
    [InlineData("Rent", 860, "Hardgrav11", 860, "Transfer", "Transfer to Other Bank NetBank Hardgrav11", true)]
    [InlineData("Neuron", 12, null, 12, "NEURON MOBILITY", "", true)]                  // no MatchText: uses Name
    [InlineData("Internet", 95, "Superloop", 96, "Superloop", "PayTo SUPERLOOP", false)] // different amount
    [InlineData("Internet", 95, "Superloop", 95, "Telstra", "PayTo TELSTRA", false)]    // different merchant
    [InlineData("Neuron", 12, null, 12, "Apple Pay", "", false)]                        // unknown merchant
    [InlineData("Rent", 860, "Rent", 860, "Parent Teacher Assoc", "", false)]           // whole words only
    public void Matches_fixed_expenses(string name, double amount, string? matchText, double price,
        string merchant, string text, bool expected)
    {
        var fixedExpense = new RecurringExpense { Name = name, Amount = (decimal)amount, MatchText = matchText };
        Assert.Equal(expected, RecurringMatcher.Matches(fixedExpense, (decimal)price, merchant, text));
    }
}
