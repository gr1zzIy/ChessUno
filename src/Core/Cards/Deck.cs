using System.Security.Cryptography;

namespace RookFlux.Core.Cards;

public sealed record Card(int Id, string Color, int Lane, string Effect);

public sealed class Deck
{
    public const int Limit = 4;
    public List<Card> Stock { get; set; } = [];
    public List<Card> Pile { get; set; } = [];
    public List<Card> Light { get; set; } = [];
    public List<Card> Dark { get; set; } = [];

    public List<Card> Hand(bool white) => white ? Light : Dark;

    public static Deck Deal()
    {
        var deck = new Deck();
        int id = 0;
        foreach (string color in new[] { "Coral", "Azure", "Mint", "Gold" })
        {
            for (int lane = 1; lane <= 4; lane++)
                for (int copy = 0; copy < 3; copy++)
                    deck.Stock.Add(new(++id, color, lane, "Ward"));
            deck.Stock.Add(new(++id, color, 0, "Silence"));
            deck.Stock.Add(new(++id, color, 0, "Prism"));
        }
        Shuffle(deck.Stock);
        deck.Pile.Add(deck.Take());
        for (int i = 0; i < Limit; i++)
        {
            deck.Draw(true);
            deck.Draw(false);
        }
        return deck;
    }

    public void Draw(bool white)
    {
        var hand = Hand(white);
        var next = Take();
        if (hand.Count == Limit)
        {
            Stock.Insert(0, hand[0]);
            hand.RemoveAt(0);
        }
        hand.Add(next);
    }

    public void Play(bool white, Card card)
    {
        Hand(white).Remove(card);
        Pile.Add(card);
        if (card.Effect == "Prism")
        {
            Draw(white);
            if (Hand(white).Count < Limit) Draw(white);
        }
    }

    private Card Take()
    {
        if (Stock.Count == 0)
        {
            Stock.AddRange(Pile.SkipLast(1));
            Pile.RemoveRange(0, Pile.Count - 1);
            Shuffle(Stock);
        }
        var card = Stock[^1];
        Stock.RemoveAt(Stock.Count - 1);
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
