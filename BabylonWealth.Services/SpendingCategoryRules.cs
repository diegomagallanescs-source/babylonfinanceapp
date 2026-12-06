using System.Text.RegularExpressions;
using BabylonWealth.Core.Interfaces.Services;

namespace BabylonWealth.Services;

/// <summary>
/// Our own category overrides for merchants Plaid files somewhere we disagree with
/// (e.g. Costco comes back as "General merchandise" but here it is groceries;
/// Costco gas / transportation charges are left as Plaid filed them).
/// Applied once, right after transactions are loaded, so every total and list agrees.
/// To add a merchant, add one line to <see cref="Rules"/>.
/// </summary>
public static class SpendingCategoryRules
{
    private const string FoodAndDrink = "FOOD_AND_DRINK";

    /// <summary>Merchant text (matched anywhere in the merchant or transaction name, ignoring case) → Plaid-style primary category.</summary>
    private static readonly (string MerchantContains, string CategoryPrimary)[] Rules =
    [
        ("costco", FoodAndDrink),
    ];

    public static IReadOnlyList<PlaidTransaction> Apply(IReadOnlyList<PlaidTransaction> transactions) =>
        transactions.Select(Apply).ToList();

    public static PlaidTransaction Apply(PlaidTransaction t)
    {
        // Never touch money moves or income: a rule must not turn a transfer or card payment into spending.
        if (t.CategoryPrimary is "TRANSFER_IN" or "TRANSFER_OUT" or "INCOME"
            || t.CategoryDetailed == "LOAN_PAYMENTS_CREDIT_CARD_PAYMENT")
            return t;

        // Fuel is already filed correctly by Plaid; keep it under Transportation.
        if (IsFuel(t)) return t;

        foreach (var (merchantContains, category) in Rules)
        {
            if (Mentions(t.MerchantName, merchantContains) || Mentions(t.Name, merchantContains))
                return t with { CategoryPrimary = category };
        }

        return t;
    }

    /// <summary>Plaid calls it transportation, or the name says "gas" as a word (so "Las Vegas" does not count).</summary>
    private static bool IsFuel(PlaidTransaction t) =>
        t.CategoryPrimary == "TRANSPORTATION"
        || IsGasWord(t.MerchantName)
        || IsGasWord(t.Name);

    private static bool IsGasWord(string? text) =>
        text is not null && GasWord.IsMatch(text);

    private static readonly Regex GasWord = new(@"\bgas\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static bool Mentions(string? text, string needle) =>
        text is not null && text.Contains(needle, StringComparison.OrdinalIgnoreCase);
}
