namespace RookFlux.Core.Cards;

public static class CardRules
{
    public static int Moves(Card card) => card.Effect switch
    {
        "Number" => card.Number,
        "PlusTwo" => 3,
        "PlusFour" => 5,
        "Skip" or "Reverse" or "Wild" => 1,
        _ => throw new RuleViolation("Невідома карта.")
    };

    public static string Resolve(Card card, string? choice)
    {
        if (card.Effect == "Wild")
            return choice is "Skip" or "Reverse" or "PlusTwo" ? choice :
                throw new RuleViolation("Обери дію джокера.");
        if (choice != null) throw new RuleViolation("Вибір доступний лише для джокера.");
        return card.Effect;
    }
}
