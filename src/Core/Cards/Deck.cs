using System.Security.Cryptography;

namespace ChessUno.Core.Cards;

public sealed record Card(int Id, string Color, int Number, string Effect);

public sealed class Deck
{
    public List<Card> Stock { get; set; } = [];
    public List<Card> Pile { get; set; } = [];

    public static Deck Deal()
    {
        var deck = new Deck();
        int id = 0;
        // На кожен колір припадає 16 числових і 16 спеціальних карт.
        foreach (string color in new[] { "Coral", "Azure", "Mint", "Gold" })
        {
            for (int number = 0; number <= 9; number++)
            {
                int copies = number switch { 1 => 4, 2 => 3, 3 => 2, _ => 1 };
                for (int i = 0; i < copies; i++)
                    deck.Stock.Add(new(++id, color, number, "Number"));
            }
            foreach (string effect in new[] { "Skip", "Reverse", "PlusTwo", "Wild", "PlusFour" })
                for (int i = 0; i < (effect == "PlusTwo" ? 4 : 3); i++)
                    deck.Stock.Add(new(++id, color, 0, effect));
        }
        Shuffle(deck.Stock);
        return deck;
    }

    public Card Reveal()
    {
        if (Stock.Count == 0)
        {
            Stock.AddRange(Pile);
            Pile.Clear();
            Shuffle(Stock);
        }
        var card = Stock[^1];
        Stock.RemoveAt(Stock.Count - 1);
        Pile.Add(card);
        return card;
    }

    private static void Shuffle(List<Card> cards)
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }
}
