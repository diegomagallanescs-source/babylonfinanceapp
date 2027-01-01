using BabylonWealth.Core.DTOs.Requests;
using BabylonWealth.Core.DTOs.Responses;
using BabylonWealth.Core.Entities;
using BabylonWealth.Core.Exceptions;
using BabylonWealth.Core.Interfaces.Repositories;
using BabylonWealth.Core.Interfaces.Services;
using BabylonWealth.Services;
using Moq;

namespace BabylonWealth.Tests.Services;

public class PlaidServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);

    private readonly Mock<IPlaidItemRepository> _repo = new();
    private readonly Mock<IPlaidClient> _plaid = new();
    private readonly Mock<ITokenProtector> _protector = new();
    private readonly PlaidService _service;
    private readonly Guid _userId = Guid.NewGuid();

    public PlaidServiceTests()
    {
        _plaid.SetupGet(p => p.Environment).Returns("production");
        _protector.Setup(p => p.Protect(It.IsAny<string>())).Returns<string>(s => "enc:" + s);
        _protector.Setup(p => p.Unprotect(It.IsAny<string>())).Returns<string>(s => s["enc:".Length..]);
        _service = new PlaidService(_repo.Object, _plaid.Object, _protector.Object);
    }

    private PlaidItem Item(string env = "production", string name = "Chase", string token = "access-1") =>
        PlaidItem.Create(_userId, "item-" + Guid.NewGuid(), "enc:" + token, "ins_1", name, env);

    private void GivenItems(params PlaidItem[] items) =>
        _repo.Setup(r => r.GetAllByUserAsync(_userId)).ReturnsAsync(items);

    private static PlaidAccount Checking(decimal current) =>
        new("acc-chk", "Checking", null, "0001", "depository", "checking", current, current, null, "USD");

    private static PlaidAccount Card(decimal owed) =>
        new("acc-cc", "Sapphire", null, "0002", "credit", "credit card", owed, null, 5000m, "USD");

    private static PlaidTransaction Txn(decimal amount, DateOnly date, string primary, string? detailed = null, bool pending = false) =>
        new(Guid.NewGuid().ToString(), "acc-chk", amount, "Merchant", null, date, pending, primary, detailed);

    private void GivenBank(PlaidItem item, PlaidAccount[] accounts, PlaidTransaction[] txns)
    {
        var token = "access-1";
        _plaid.Setup(p => p.GetAccountsAsync(token, It.IsAny<CancellationToken>())).ReturnsAsync(accounts);
        _plaid.Setup(p => p.GetTransactionsAsync(token, It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(txns);
        GivenItems(item);
    }

    // ── ExchangePublicTokenAsync ──────────────────────────────

    [Fact]
    public async Task ExchangePublicTokenAsync_StoresEncryptedTokenNeverPlaintext()
    {
        _plaid.Setup(p => p.ExchangePublicTokenAsync("public-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlaidTokenExchange("access-secret", "item-9"));
        _repo.Setup(r => r.GetByPlaidItemIdAsync(_userId, "item-9")).ReturnsAsync((PlaidItem?)null);
        _repo.Setup(r => r.CreateAsync(It.IsAny<PlaidItem>())).ReturnsAsync((PlaidItem i) => i);

        var dto = await _service.ExchangePublicTokenAsync(_userId,
            new ExchangePlaidPublicTokenRequest { PublicToken = "public-1", InstitutionName = "Chase" });

        _repo.Verify(r => r.CreateAsync(It.Is<PlaidItem>(i =>
            i.EncryptedAccessToken == "enc:access-secret" &&
            i.Environment == "production" &&
            i.UserId == _userId)), Times.Once);
        Assert.Equal("Chase", dto.InstitutionName);
    }

    [Fact]
    public async Task ExchangePublicTokenAsync_WhenItemAlreadyLinked_ReturnsExistingWithoutCreating()
    {
        var existing = Item();
        _plaid.Setup(p => p.ExchangePublicTokenAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlaidTokenExchange("access-x", "item-dup"));
        _repo.Setup(r => r.GetByPlaidItemIdAsync(_userId, "item-dup")).ReturnsAsync(existing);

        var dto = await _service.ExchangePublicTokenAsync(_userId,
            new ExchangePlaidPublicTokenRequest { PublicToken = "public-2" });

        Assert.Equal(existing.Id, dto.Id);
        _repo.Verify(r => r.CreateAsync(It.IsAny<PlaidItem>()), Times.Never);
    }

    [Fact]
    public async Task ExchangePublicTokenAsync_WhenEncryptionKeyMissing_FailsBeforeCallingPlaid()
    {
        _protector.Setup(p => p.EnsureConfigured()).Throws(new ValidationException("key missing"));

        await Assert.ThrowsAsync<ValidationException>(() =>
            _service.ExchangePublicTokenAsync(_userId, new ExchangePlaidPublicTokenRequest { PublicToken = "public-1" }));

        // Plaid's exchange creates a billable Item and returns a token we could never recover.
        _plaid.Verify(p => p.ExchangePublicTokenAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateLinkTokenAsync_WhenEncryptionKeyMissing_FailsBeforeCallingPlaid()
    {
        _protector.Setup(p => p.EnsureConfigured()).Throws(new ValidationException("key missing"));

        await Assert.ThrowsAsync<ValidationException>(() => _service.CreateLinkTokenAsync(_userId));

        _plaid.Verify(p => p.CreateLinkTokenAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExchangePublicTokenAsync_WithBlankPublicToken_ThrowsValidation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            _service.ExchangePublicTokenAsync(_userId, new ExchangePlaidPublicTokenRequest { PublicToken = " " }));
    }

    // ── RemoveItemAsync ───────────────────────────────────────

    [Fact]
    public async Task RemoveItemAsync_WhenPlaidAlreadyForgotItem_StillSoftDeletesLocally()
    {
        var item = Item();
        _repo.Setup(r => r.GetByIdAsync(item.Id, _userId)).ReturnsAsync(item);
        _plaid.Setup(p => p.RemoveItemAsync("access-1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PlaidApiException("gone", "ITEM_ERROR", "ITEM_NOT_FOUND"));

        await _service.RemoveItemAsync(_userId, item.Id);

        _repo.Verify(r => r.SoftDeleteAsync(item.Id, _userId), Times.Once);
    }

    [Fact]
    public async Task RemoveItemAsync_WithUnknownId_ThrowsNotFound()
    {
        _repo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), _userId)).ReturnsAsync((PlaidItem?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.RemoveItemAsync(_userId, Guid.NewGuid()));
    }

    // ── Balance summary (feeds the daily snapshot) ────────────

    [Fact]
    public async Task GetBalanceSummaryAsync_SumsCashCardsAndLoansIntoANetBalance()
    {
        var mortgage = new PlaidAccount("acc-loan", "Mortgage", null, "9999", "loan", "mortgage", 250_000m, null, null, "USD");
        GivenBank(Item(), [Checking(1_000m), Card(300m), mortgage], []);

        var result = await _service.GetBalanceSummaryAsync(_userId);

        Assert.True(result.HasLinkedBanks);
        Assert.True(result.AllBanksReadable);
        Assert.Equal(1_000m, result.CashTotal);
        Assert.Equal(300m, result.CreditOwed);
        Assert.Equal(250_000m, result.LoanOwed);
        Assert.Equal(1_000m - 300m - 250_000m, result.NetBalance);
    }

    [Fact]
    public async Task GetBalanceSummaryAsync_DoesNotFetchTransactions()
    {
        GivenBank(Item(), [Checking(1_000m)], []);

        await _service.GetBalanceSummaryAsync(_userId);

        _plaid.Verify(p => p.GetTransactionsAsync(It.IsAny<string>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetBalanceSummaryAsync_WhenABankFails_IsFlaggedNotReadableInsteadOfThrowing()
    {
        GivenItems(Item());
        _plaid.Setup(p => p.GetAccountsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PlaidApiException("login needed", "ITEM_ERROR", "ITEM_LOGIN_REQUIRED"));

        var result = await _service.GetBalanceSummaryAsync(_userId);

        Assert.True(result.HasLinkedBanks);
        Assert.False(result.AllBanksReadable);
    }

    [Fact]
    public async Task GetBalanceSummaryAsync_WithNoBanks_ReportsNoLinkedBanksWithoutCallingPlaid()
    {
        GivenItems();

        var result = await _service.GetBalanceSummaryAsync(_userId);

        Assert.False(result.HasLinkedBanks);
        _plaid.Verify(p => p.GetAccountsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HasLinkedBanksAsync_CountsOnlyBanksFromTheCurrentEnvironment()
    {
        GivenItems(Item(env: "sandbox"));
        Assert.False(await _service.HasLinkedBanksAsync(_userId));

        GivenItems(Item(env: "sandbox"), Item(env: "production"));
        Assert.True(await _service.HasLinkedBanksAsync(_userId));
    }

    // ── Net worth for the Portfolio page ─────────────────────

    [Fact]
    public async Task GetNetWorthAsync_IsCashMinusCardsMinusLoans_WithMatchingBreakdown()
    {
        var mortgage = new PlaidAccount("acc-loan", "Mortgage", null, "9999", "loan", "mortgage", 100_000m, null, null, "USD");
        GivenBank(Item(), [Checking(1_200m), Card(500m), mortgage], []);

        var nw = await _service.GetNetWorthAsync(_userId);

        Assert.Equal(1_200m - 500m - 100_000m, nw.LiquidNetWorth);
        Assert.Equal(nw.LiquidNetWorth, nw.TotalNetWorth);     // no property equity
        Assert.Equal(1_200m, nw.TotalAssets);
        Assert.Equal(100_500m, nw.TotalLiabilities);
        Assert.Equal(500m, nw.TotalCreditUsed);
        Assert.False(nw.HasProperties);
        Assert.True(nw.HasLinkedBanks);
        Assert.True(nw.AllBanksReadable);
    }

    [Fact]
    public async Task GetNetWorthAsync_ComputesCreditUtilizationFromCardLimits()
    {
        // Card(): $5,000 limit. $500 owed → 10%.
        GivenBank(Item(), [Checking(1_000m), Card(500m)], []);

        var nw = await _service.GetNetWorthAsync(_userId);

        Assert.Equal(5_000m, nw.TotalCreditLimit);
        Assert.Equal(10m, nw.CreditUtilizationPercent);
    }

    [Fact]
    public async Task GetNetWorthAsync_WithoutCreditCards_HasNoUtilization()
    {
        GivenBank(Item(), [Checking(1_000m)], []);

        var nw = await _service.GetNetWorthAsync(_userId);

        Assert.Null(nw.CreditUtilizationPercent);
    }

    [Fact]
    public async Task GetNetWorthAsync_WithNoBanks_ReportsNotLinked()
    {
        GivenItems();

        var nw = await _service.GetNetWorthAsync(_userId);

        Assert.False(nw.HasLinkedBanks);
        Assert.Equal(0m, nw.LiquidNetWorth);
    }

    [Fact]
    public async Task GetNetWorthAsync_WhenABankFails_FlagsTheFiguresAsIncomplete()
    {
        GivenItems(Item());
        _plaid.Setup(p => p.GetAccountsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PlaidApiException("login needed", "ITEM_ERROR", "ITEM_LOGIN_REQUIRED"));

        var nw = await _service.GetNetWorthAsync(_userId);

        Assert.True(nw.HasLinkedBanks);
        Assert.False(nw.AllBanksReadable);
    }

    // ── Month breakdown (feeds the saved History) ─────────────

    [Fact]
    public async Task GetMonthBreakdownAsync_RequestsExactlyTheCalendarMonth()
    {
        GivenBank(Item(), [Checking(1_000m)], []);

        await _service.GetMonthBreakdownAsync(_userId, 2026, 2); // a 28-day month

        _plaid.Verify(p => p.GetTransactionsAsync("access-1", new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetMonthBreakdownAsync_CountsOnlyThatMonthsSpending_NotNeighbouringDaysOrTransfers()
    {
        GivenBank(Item(), [Checking(1_000m)],
        [
            Txn(30m, new DateOnly(2026, 12, 1), "FOOD_AND_DRINK"),     // first day counts
            Txn(70m, new DateOnly(2026, 12, 31), "FOOD_AND_DRINK"),    // last day counts
            Txn(500m, new DateOnly(2026, 11, 30), "TRAVEL"),           // November — excluded
            Txn(800m, new DateOnly(2027, 1, 1), "TRAVEL"),             // January — excluded
            Txn(900m, new DateOnly(2026, 12, 10), "TRANSFER_OUT"),     // internal move — excluded
            Txn(-2_000m, new DateOnly(2026, 12, 15), "INCOME")         // money in — excluded
        ]);

        var result = await _service.GetMonthBreakdownAsync(_userId, 2026, 12);

        Assert.NotNull(result);
        Assert.Equal(100m, result.TotalSpent);
        var only = Assert.Single(result.Categories);
        Assert.Equal("Food and drink", only.Category);
        Assert.Equal(100m, only.Total);
    }

    [Fact]
    public async Task GetMonthBreakdownAsync_RanksCategoriesAndTheirAmountsAddUpToTheTotal()
    {
        GivenBank(Item(), [Checking(1_000m)],
        [
            Txn(237.58m, new DateOnly(2026, 12, 3), "GENERAL_MERCHANDISE"),
            Txn(128.20m, new DateOnly(2026, 12, 4), "FOOD_AND_DRINK"),
            Txn(10m, new DateOnly(2026, 12, 5), "FOOD_AND_DRINK"),
            Txn(5m, new DateOnly(2026, 12, 6), null!)                  // uncategorised → "Other"
        ]);

        var result = await _service.GetMonthBreakdownAsync(_userId, 2026, 12);

        Assert.NotNull(result);
        Assert.Equal(["General merchandise", "Food and drink", "Other"], result.Categories.Select(c => c.Category));
        Assert.Equal(result.TotalSpent, result.Categories.Sum(c => c.Total));
        Assert.Equal(380.78m, result.TotalSpent);
    }

    [Fact]
    public async Task GetMonthBreakdownAsync_WithCostcoFiledAsGeneralMerchandise_CountsItAsFoodAndDrink()
    {
        var costco = Txn(200m, new DateOnly(2026, 12, 3), "GENERAL_MERCHANDISE") with { MerchantName = "Costco" };
        GivenBank(Item(), [Checking(1_000m)], [costco, Txn(50m, new DateOnly(2026, 12, 4), "GENERAL_MERCHANDISE")]);

        var result = await _service.GetMonthBreakdownAsync(_userId, 2026, 12);

        Assert.NotNull(result);
        Assert.Equal(["Food and drink", "General merchandise"], result.Categories.Select(c => c.Category));
        Assert.Equal(200m, result.Categories[0].Total);
        Assert.Equal(250m, result.TotalSpent);
    }

    [Fact]
    public async Task GetMonthBreakdownAsync_WhenABankCannotBeRead_ReturnsNullSoNothingPartialIsSaved()
    {
        GivenItems(Item());
        _plaid.Setup(p => p.GetTransactionsAsync(It.IsAny<string>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PlaidApiException("login needed", "ITEM_ERROR", "ITEM_LOGIN_REQUIRED"));

        Assert.Null(await _service.GetMonthBreakdownAsync(_userId, 2026, 12));
    }

    [Fact]
    public async Task GetMonthBreakdownAsync_WithNoBanks_ReturnsNullWithoutCallingPlaid()
    {
        GivenItems();

        Assert.Null(await _service.GetMonthBreakdownAsync(_userId, 2026, 12));
        _plaid.Verify(p => p.GetTransactionsAsync(It.IsAny<string>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── GetTodayInsightsAsync ─────────────────────────────────

    [Fact]
    public async Task GetTodayInsightsAsync_WithNoLinkedItems_ReturnsEmptyShellWithoutCallingPlaid()
    {
        GivenItems();

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.False(result.HasLinkedItems);
        _plaid.Verify(p => p.GetAccountsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_IgnoresItemsFromOtherPlaidEnvironment()
    {
        GivenItems(Item(env: "sandbox"));

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.False(result.HasLinkedItems);
        _plaid.Verify(p => p.GetAccountsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_ExcludesTransfersAndCardPaymentsFromSpending()
    {
        GivenBank(Item(), [Checking(1000m)],
        [
            Txn(40m, Today, "FOOD_AND_DRINK"),
            Txn(200m, Today, "TRANSFER_OUT"),
            Txn(500m, Today, "LOAN_PAYMENTS", "LOAN_PAYMENTS_CREDIT_CARD_PAYMENT"),
            Txn(-300m, Today, "TRANSFER_IN")
        ]);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.Equal(40m, result.TodaySpending);
        Assert.Equal(40m, result.Last30DaysSpending);
        Assert.Equal(0m, result.Last30DaysIncome);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_SeparatesTodayFromSevenDayAndThirtyDayWindows()
    {
        GivenBank(Item(), [Checking(1000m)],
        [
            Txn(10m, Today, "FOOD_AND_DRINK"),
            Txn(20m, Today.AddDays(-6), "FOOD_AND_DRINK"),   // inside 7-day window
            Txn(30m, Today.AddDays(-7), "TRAVEL"),            // outside 7-day, inside 30-day
            Txn(60m, Today.AddDays(-29), "TRAVEL"),           // oldest day in window
            Txn(999m, Today.AddDays(-30), "TRAVEL")           // outside window → ignored
        ]);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.Equal(10m, result.TodaySpending);
        Assert.Equal(30m, result.Last7DaysSpending);
        Assert.Equal(120m, result.Last30DaysSpending);
        Assert.Equal(4m, result.DailyAverage30Days);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_SpentThisMonth_CoversFirstOfMonthThroughToday()
    {
        // Today is Dec 5, so the month window is Dec 1–5.
        GivenBank(Item(), [Checking(1000m)],
        [
            Txn(10m, new DateOnly(2026, 12, 5), "FOOD_AND_DRINK"),
            Txn(20m, new DateOnly(2026, 12, 1), "FOOD_AND_DRINK"),   // the 1st counts
            Txn(500m, new DateOnly(2026, 11, 30), "TRAVEL"),          // last month — excluded
            Txn(300m, new DateOnly(2026, 12, 3), "TRANSFER_OUT")      // internal move — excluded
        ]);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.Equal(30m, result.SpentThisMonth);
        Assert.Equal(7000m, result.MonthlyBudget);
        Assert.Equal(6970m, result.LeftToSpend);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_MonthAndTodayLists_ContainOnlyCountedCharges()
    {
        GivenBank(Item(), [Checking(1000m)],
        [
            Txn(15m, Today, "FOOD_AND_DRINK"),
            Txn(25m, new DateOnly(2026, 12, 2), "GENERAL_MERCHANDISE"),
            Txn(900m, Today, "TRANSFER_OUT"),                                   // internal move
            Txn(-2000m, Today, "INCOME"),                                       // money in
            Txn(60m, new DateOnly(2026, 11, 30), "TRAVEL")                      // last month
        ]);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.Equal(15m, Assert.Single(result.TodayTransactions).Amount);
        Assert.Equal([15m, 25m], result.MonthTransactions.Select(t => t.Amount));
        Assert.Equal(result.SpentThisMonth, result.MonthTransactions.Sum(t => t.Amount));
    }

    [Fact]
    public async Task GetTodayInsightsAsync_ReturnsWeeklyPlanForTheCurrentMonthOnly()
    {
        GivenBank(Item(), [Checking(1000m)],
        [
            Txn(100m, new DateOnly(2026, 12, 3), "FOOD_AND_DRINK"),
            Txn(500m, new DateOnly(2026, 11, 29), "TRAVEL")
        ]);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.Equal(5, result.MonthWeeks.Count);
        Assert.Equal(100m, result.MonthWeeks[0].Spent);
        Assert.Equal([3000m, 1000m, 1000m, 1000m, 1000m], result.MonthWeeks.Select(w => w.Target));
        Assert.Equal(7000m, result.ProjectedMonthTotal); // week 1 is still expected to reach its $3,000 target
        Assert.True(result.OnTrack);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_LeftToSpend_GoesNegativeWhenOverBudget()
    {
        GivenBank(Item(), [Checking(1000m)], [Txn(7250m, Today, "GENERAL_MERCHANDISE")]);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.Equal(-250m, result.LeftToSpend);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_LateInLongMonth_FetchesBackToTheFirst()
    {
        // Dec 31: the 1st is 30 days back, older than the 30-day window start (Dec 2).
        var dec31 = new DateOnly(2026, 12, 31);
        GivenBank(Item(), [Checking(1000m)], [Txn(40m, new DateOnly(2026, 12, 1), "FOOD_AND_DRINK")]);

        var result = await _service.GetTodayInsightsAsync(_userId, dec31);

        _plaid.Verify(p => p.GetTransactionsAsync("access-1", new DateOnly(2026, 12, 1), dec31, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(40m, result.SpentThisMonth);
        Assert.Equal(0m, result.Last30DaysSpending); // the Dec 1 purchase is outside the 30-day window
    }

    [Fact]
    public async Task GetTodayInsightsAsync_LoanAccounts_AreSummedSeparatelyFromCredit()
    {
        var mortgage = new PlaidAccount("acc-loan", "Mortgage", null, "9999", "loan", "mortgage", 250_000m, null, null, "USD");
        GivenBank(Item(), [Checking(0m), Card(300m), mortgage], []);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.Equal(250_000m, result.LoanOwed);
        Assert.Equal(300m, result.CreditOwed);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_MonthCategories_AreRankedWithShareOfTheMonth()
    {
        GivenBank(Item(), [Checking(0m)],
        [
            Txn(75m, Today, "FOOD_AND_DRINK"),
            Txn(25m, new DateOnly(2026, 12, 1), "TRAVEL")
        ]);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.Equal("Food and drink", result.MonthCategories[0].Category);
        Assert.Equal(0.75m, result.MonthCategories[0].Share);
        Assert.Equal("Travel", result.MonthCategories[1].Category);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_MonthCategories_CoverTheCurrentMonthOnlyAndAddUpToTheMonth()
    {
        GivenBank(Item(), [Checking(0m)],
        [
            Txn(10m, Today, "FOOD_AND_DRINK"),
            Txn(20m, Today, "TRAVEL"),
            Txn(30m, Today, "RENT_AND_UTILITIES"),
            Txn(40m, Today, "ENTERTAINMENT"),
            Txn(50m, Today, "PERSONAL_CARE"),
            Txn(60m, Today, "GENERAL_MERCHANDISE"),
            Txn(70m, Today, null!),                                // uncategorised → "Other"
            Txn(999m, new DateOnly(2026, 11, 30), "TRAVEL"),       // last month — excluded
            Txn(500m, Today, "TRANSFER_OUT")                       // internal move — excluded
        ]);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        // All seven categories show — not just a top five — so the breakdown sums to the month.
        Assert.Equal(7, result.MonthCategories.Count);
        Assert.Equal("Other", result.MonthCategories[0].Category);
        Assert.Equal(result.SpentThisMonth, result.MonthCategories.Sum(c => c.Total));
        Assert.Equal(280m, result.SpentThisMonth);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_EachCategoryTotalEqualsItsMonthTransactions()
    {
        GivenBank(Item(), [Checking(0m)],
        [
            Txn(1200m, new DateOnly(2026, 12, 1), "RENT_AND_UTILITIES"),
            Txn(85m, new DateOnly(2026, 12, 3), "RENT_AND_UTILITIES"),
            Txn(40m, Today, "FOOD_AND_DRINK")
        ]);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        // The category drill-down in the UI filters MonthTransactions by label, so these must agree.
        foreach (var c in result.MonthCategories)
            Assert.Equal(c.Total, result.MonthTransactions.Where(t => t.Category == c.Category).Sum(t => t.Amount));
        Assert.Equal("Rent and utilities", result.MonthCategories[0].Category);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_CountsOnlyIncomeCategoryDepositsAsIncome()
    {
        GivenBank(Item(), [Checking(0m)],
        [
            Txn(-2500m, Today.AddDays(-3), "INCOME"),
            Txn(-80m, Today.AddDays(-2), "GENERAL_MERCHANDISE") // a refund, not income
        ]);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.Equal(2500m, result.Last30DaysIncome);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_AggregatesBalancesByAccountType()
    {
        GivenBank(Item(), [Checking(1200m), Card(300m)], []);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.Equal(1200m, result.CashTotal);
        Assert.Equal(300m, result.CreditOwed);
    }

    [Theory]
    [InlineData("ITEM_LOGIN_REQUIRED", PlaidItemHealth.ReauthRequired)]
    [InlineData("PRODUCT_NOT_READY", PlaidItemHealth.Preparing)]
    [InlineData("INTERNAL_SERVER_ERROR", PlaidItemHealth.Error)]
    public async Task GetTodayInsightsAsync_WhenPlaidFails_DegradesToItemStatusInsteadOfThrowing(
        string code, PlaidItemHealth expected)
    {
        GivenItems(Item());
        _plaid.Setup(p => p.GetAccountsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PlaidApiException("nope", "ITEM_ERROR", code));
        _plaid.Setup(p => p.GetTransactionsAsync(It.IsAny<string>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PlaidApiException("nope", "ITEM_ERROR", code));

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        Assert.True(result.HasLinkedItems);
        Assert.Equal(expected, Assert.Single(result.Items).Health);
    }

    // ── GetTodayInsightsAsync, live balances (the Refresh button) ─

    [Fact]
    public async Task GetTodayInsightsAsync_ByDefault_NeverMakesTheBilledLiveCall()
    {
        GivenBank(Item(), [Checking(1200m)], []);

        var result = await _service.GetTodayInsightsAsync(_userId, Today);

        _plaid.Verify(p => p.GetLiveAccountsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Null(Assert.Single(result.Items).LiveBalance);
    }

    [Fact]
    public async Task GetTodayInsightsAsync_WithLiveBalances_UsesTheBanksOwnFigureAndCallsOncePerBank()
    {
        GivenBank(Item(), [Checking(1200m)], []);
        _plaid.Setup(p => p.GetLiveAccountsAsync("access-1", It.IsAny<CancellationToken>())).ReturnsAsync(new[] { Checking(950m) });

        var result = await _service.GetTodayInsightsAsync(_userId, Today, liveBalances: true);

        Assert.Equal(950m, result.CashTotal);
        Assert.True(Assert.Single(result.Items).LiveBalance);
        _plaid.Verify(p => p.GetLiveAccountsAsync("access-1", It.IsAny<CancellationToken>()), Times.Once);
        _plaid.Verify(p => p.GetAccountsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    public static TheoryData<Exception> LiveFailures => new()
    {
        new PlaidApiException("Too many balance checks.", "RATE_LIMIT_EXCEEDED", "BALANCE_LIMIT"),
        new TaskCanceledException("timed out"),
        new HttpRequestException("no connection")
    };

    [Theory]
    [MemberData(nameof(LiveFailures))]
    public async Task GetTodayInsightsAsync_WhenTheLiveCallFails_ShowsTheSavedBalanceAndSaysSo(Exception failure)
    {
        GivenBank(Item(), [Checking(1200m)], []);
        _plaid.Setup(p => p.GetLiveAccountsAsync("access-1", It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        var result = await _service.GetTodayInsightsAsync(_userId, Today, liveBalances: true);

        Assert.Equal(1200m, result.CashTotal);
        var status = Assert.Single(result.Items);
        Assert.Equal(PlaidItemHealth.Ready, status.Health);
        Assert.False(status.LiveBalance);
        Assert.False(string.IsNullOrWhiteSpace(status.Message));
    }

    [Fact]
    public async Task GetTodayInsightsAsync_WithLiveBalances_WhenTheBankNeedsALogin_ReportsReauth()
    {
        GivenBank(Item(), [Checking(1200m)], []);
        _plaid.Setup(p => p.GetLiveAccountsAsync("access-1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PlaidApiException("log in", "ITEM_ERROR", "ITEM_LOGIN_REQUIRED"));

        var result = await _service.GetTodayInsightsAsync(_userId, Today, liveBalances: true);

        Assert.Equal(PlaidItemHealth.ReauthRequired, Assert.Single(result.Items).Health);
    }

    [Fact]
    public async Task GetBalanceSummaryAsync_ForSnapshotsAndPortfolio_NeverMakesTheBilledLiveCall()
    {
        GivenBank(Item(), [Checking(1200m)], []);

        await _service.GetBalanceSummaryAsync(_userId);

        _plaid.Verify(p => p.GetLiveAccountsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
