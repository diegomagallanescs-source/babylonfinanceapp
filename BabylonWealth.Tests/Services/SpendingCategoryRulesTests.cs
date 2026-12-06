using BabylonWealth.Core.Interfaces.Services;
using BabylonWealth.Services;

namespace BabylonWealth.Tests.Services;

public class SpendingCategoryRulesTests
{
    private static PlaidTransaction Txn(string name, string? merchant, string? primary, string? detailed = null, decimal amount = 100m) =>
        new("t-1", "acc-1", amount, name, merchant, new DateOnly(2026, 12, 3), false, primary, detailed);

    [Fact]
    public void Apply_CostcoMerchantFiledAsGeneralMerchandise_BecomesFoodAndDrink()
    {
        var result = SpendingCategoryRules.Apply(Txn("COSTCO WHSE #123", "Costco", "GENERAL_MERCHANDISE"));

        Assert.Equal("FOOD_AND_DRINK", result.CategoryPrimary);
    }

    [Fact]
    public void Apply_CostcoOnlyInTheTransactionName_StillMatchesIgnoringCase()
    {
        var result = SpendingCategoryRules.Apply(Txn("Costco Wholesale", null, "GENERAL_MERCHANDISE"));

        Assert.Equal("FOOD_AND_DRINK", result.CategoryPrimary);
    }

    [Fact]
    public void Apply_UncategorisedCostco_BecomesFoodAndDrink()
    {
        var result = SpendingCategoryRules.Apply(Txn("costco", null, null));

        Assert.Equal("FOOD_AND_DRINK", result.CategoryPrimary);
    }

    [Fact]
    public void Apply_CostcoFiledAsTransportation_StaysTransportation()
    {
        var original = Txn("COSTCO WHSE #123", "Costco", "TRANSPORTATION", "TRANSPORTATION_GAS");

        Assert.Equal(original, SpendingCategoryRules.Apply(original));
    }

    [Theory]
    [InlineData("COSTCO GAS #456", "Costco Gas")]
    [InlineData("Costco Gas", null)]
    [InlineData("costco gas station", "Costco")]
    public void Apply_CostcoGasByName_IsLeftAlone(string name, string? merchant)
    {
        var original = Txn(name, merchant, "GENERAL_MERCHANDISE");

        Assert.Equal(original, SpendingCategoryRules.Apply(original));
    }

    [Fact]
    public void Apply_CostcoNameThatOnlyContainsGasInsideAnotherWord_StillBecomesFoodAndDrink()
    {
        var result = SpendingCategoryRules.Apply(Txn("COSTCO WHSE LAS VEGAS", "Costco", "GENERAL_MERCHANDISE"));

        Assert.Equal("FOOD_AND_DRINK", result.CategoryPrimary);
    }

    [Fact]
    public void Apply_OtherMerchants_AreLeftAlone()
    {
        var original = Txn("Target", "Target", "GENERAL_MERCHANDISE");

        Assert.Equal(original, SpendingCategoryRules.Apply(original));
    }

    [Theory]
    [InlineData("TRANSFER_OUT", null)]
    [InlineData("TRANSFER_IN", null)]
    [InlineData("INCOME", null)]
    [InlineData("LOAN_PAYMENTS", "LOAN_PAYMENTS_CREDIT_CARD_PAYMENT")]
    public void Apply_NeverTurnsMoneyMovesOrIncomeIntoSpending(string primary, string? detailed)
    {
        var original = Txn("Payment to Costco Anywhere Visa", "Costco", primary, detailed);

        Assert.Equal(original, SpendingCategoryRules.Apply(original));
    }

    [Fact]
    public void Apply_List_AppliesTheRuleToEachTransaction()
    {
        var result = SpendingCategoryRules.Apply(
        [
            Txn("Costco", "Costco", "GENERAL_MERCHANDISE"),
            Txn("Target", "Target", "GENERAL_MERCHANDISE")
        ]);

        Assert.Equal(["FOOD_AND_DRINK", "GENERAL_MERCHANDISE"], result.Select(t => t.CategoryPrimary));
    }
}
