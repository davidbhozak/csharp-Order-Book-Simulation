using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

public static class Config
{
    public const string API_KEY = "your_api_key_here";
    public const string API_SECRET = "your_secret_key_here";
    public const string SYMBOL = "AAPL";
    public const int STEPS = 10;
}

public enum OrderSide { Buy, Sell }
public enum OrderType { Market, Limit }

public class Order
{
    public int Id { get; set; }
    public OrderSide Side { get; set; }
    public OrderType Type { get; set; }
    public double Price { get; set; }
    public int Quantity { get; set; }
    public int FilledQuantity { get; set; }
    public DateTime Timestamp { get; set; }
    public bool IsFilled => FilledQuantity >= Quantity;
    public int RemainingQuantity => Quantity - FilledQuantity;

    public override string ToString() =>
        $"Order #{Id} {Side} {Quantity}@{Price:F2} (filled: {FilledQuantity})";
}

public class Trade
{
    public int BuyOrderId { get; set; }
    public int SellOrderId { get; set; }
    public double Price { get; set; }
    public int Quantity { get; set; }
    public DateTime Timestamp { get; set; }

    public override string ToString() =>
        $"TRADE {Quantity}@{Price:F2} (Buy#{BuyOrderId} vs Sell#{SellOrderId})";
}

public class OrderBook
{
    private SortedDictionary<double, Queue<Order>> _bids =
        new SortedDictionary<double, Queue<Order>>(Comparer<double>.Create((a, b) => b.CompareTo(a)));

    private SortedDictionary<double, Queue<Order>> _asks =
        new SortedDictionary<double, Queue<Order>>();

    private int _nextOrderId = 1;
    public List<Trade> Trades { get; } = new List<Trade>();

    public double BestBid => _bids.Count > 0 ? _bids.First().Key : 0;
    public double BestAsk => _asks.Count > 0 ? _asks.First().Key : 0;
    public double Spread => BestAsk > 0 && BestBid > 0 ? BestAsk - BestBid : 0;
    public double MidPrice => BestAsk > 0 && BestBid > 0 ? (BestBid + BestAsk) / 2 : 0;

    public Order SubmitOrder(OrderSide side, OrderType type, double price, int quantity)
    {
        var order = new Order
        {
            Id = _nextOrderId++,
            Side = side,
            Type = type,
            Price = price,
            Quantity = quantity,
            Timestamp = DateTime.Now
        };

        if (type == OrderType.Market)
            ExecuteMarketOrder(order);
        else
            ExecuteLimitOrder(order);

        return order;
    }

    private void ExecuteMarketOrder(Order order)
    {
        var book = order.Side == OrderSide.Buy ? _asks : _bids;
        while (order.RemainingQuantity > 0 && book.Count > 0)
        {
            var bestLevel = book.First();
            var restingOrder = bestLevel.Value.Peek();
            MatchOrders(order, restingOrder, bestLevel.Key);
            if (restingOrder.IsFilled)
            {
                bestLevel.Value.Dequeue();
                if (bestLevel.Value.Count == 0)
                    book.Remove(bestLevel.Key);
            }
        }
    }

    private void ExecuteLimitOrder(Order order)
    {
        var oppositeBook = order.Side == OrderSide.Buy ? _asks : _bids;

        while (order.RemainingQuantity > 0 && oppositeBook.Count > 0)
        {
            var bestLevel = oppositeBook.First();
            bool canMatch = order.Side == OrderSide.Buy
                ? order.Price >= bestLevel.Key
                : order.Price <= bestLevel.Key;

            if (!canMatch) break;

            var restingOrder = bestLevel.Value.Peek();
            MatchOrders(order, restingOrder, bestLevel.Key);
            if (restingOrder.IsFilled)
            {
                bestLevel.Value.Dequeue();
                if (bestLevel.Value.Count == 0)
                    oppositeBook.Remove(bestLevel.Key);
            }
        }

        if (!order.IsFilled)
        {
            var book = order.Side == OrderSide.Buy ? _bids : _asks;
            if (!book.ContainsKey(order.Price))
                book[order.Price] = new Queue<Order>();
            book[order.Price].Enqueue(order);
        }
    }

    private void MatchOrders(Order aggressor, Order resting, double price)
    {
        int matchQty = Math.Min(aggressor.RemainingQuantity, resting.RemainingQuantity);
        aggressor.FilledQuantity += matchQty;
        resting.FilledQuantity += matchQty;

        var trade = new Trade
        {
            BuyOrderId = aggressor.Side == OrderSide.Buy ? aggressor.Id : resting.Id,
            SellOrderId = aggressor.Side == OrderSide.Sell ? aggressor.Id : resting.Id,
            Price = price,
            Quantity = matchQty,
            Timestamp = DateTime.Now
        };
        Trades.Add(trade);
    }

    public void PrintBook()
    {
        Console.WriteLine("\n=== ORDER BOOK ===");
        Console.WriteLine("ASKS (lowest first):");
        foreach (var level in _asks.Reverse())
            Console.WriteLine($"  {level.Key:F2} | qty: {level.Value.Sum(o => o.RemainingQuantity)}");
        Console.WriteLine($"  --- Spread: {Spread:F2} | Mid: {MidPrice:F2} ---");
        Console.WriteLine("BIDS (highest first):");
        foreach (var level in _bids)
            Console.WriteLine($"  {level.Key:F2} | qty: {level.Value.Sum(o => o.RemainingQuantity)}");
        Console.WriteLine("==================\n");
    }
}

public class MarketMaker
{
    private OrderBook _book;
    private double _spread;
    private int _orderSize;
    private double _position;
    private double _cash;
    private double _initialCash;
    private List<double> _pnlHistory = new List<double>();
    private List<double> _midPriceHistory = new List<double>();

    public double Position => _position;
    public double Cash => _cash;
    public List<double> PnlHistory => _pnlHistory;
    public List<double> MidPriceHistory => _midPriceHistory;

    public MarketMaker(OrderBook book, double initialCash, double spread, int orderSize)
    {
        _book = book;
        _initialCash = initialCash;
        _cash = initialCash;
        _spread = spread;
        _orderSize = orderSize;
    }

    public void Quote(double midPrice)
    {
        double bidPrice = Math.Round(midPrice - _spread / 2, 2);
        double askPrice = Math.Round(midPrice + _spread / 2, 2);

        var bid = _book.SubmitOrder(OrderSide.Buy, OrderType.Limit, bidPrice, _orderSize);
        var ask = _book.SubmitOrder(OrderSide.Sell, OrderType.Limit, askPrice, _orderSize);

        _cash -= bid.FilledQuantity * bidPrice;
        _position += bid.FilledQuantity;
        _cash += ask.FilledQuantity * askPrice;
        _position -= ask.FilledQuantity;

        double mtmPnl = _cash - _initialCash + _position * midPrice;
        _pnlHistory.Add(mtmPnl);
        _midPriceHistory.Add(midPrice);
    }

    public void PrintStats()
    {
        if (_pnlHistory.Count == 0) { Console.WriteLine("No data collected."); return; }
        Console.WriteLine($"\n=== SIMPLE MARKET MAKER STATS ===");
        Console.WriteLine($"Final PnL:    ${_pnlHistory.Last():F2}");
        Console.WriteLine($"Max PnL:      ${_pnlHistory.Max():F2}");
        Console.WriteLine($"Min PnL:      ${_pnlHistory.Min():F2}");
        Console.WriteLine($"Position:     {_position} shares");
        Console.WriteLine($"Cash:         ${_cash:F2}");
        Console.WriteLine($"=================================\n");
    }
}

public class AvellanedaStoikovMM
{
    private OrderBook _book;
    private double _gamma;
    private double _sigma;
    private double _k;
    private double _T;
    private int _orderSize;
    private double _position;
    private double _cash;
    private double _initialCash;
    private List<double> _pnlHistory = new List<double>();
    private List<double> _midPriceHistory = new List<double>();
    private List<double> _spreadHistory = new List<double>();

    public double Position => _position;
    public List<double> PnlHistory => _pnlHistory;
    public List<double> MidPriceHistory => _midPriceHistory;
    public List<double> SpreadHistory => _spreadHistory;

    public AvellanedaStoikovMM(OrderBook book, double initialCash,
        double gamma = 0.1, double sigma = 0.05, double k = 10.0,
        double T = 1.0, int orderSize = 20)
    {
        _book = book;
        _initialCash = initialCash;
        _cash = initialCash;
        _gamma = gamma;
        _sigma = sigma;
        _k = k;
        _T = T;
        _orderSize = orderSize;
    }

    public void Quote(double midPrice, double t)
    {
        double timeRemaining = Math.Max(_T - t, 0.001);
        double reservationPrice = midPrice - _position * _gamma * _sigma * _sigma * timeRemaining;
        double optimalSpread = _gamma * _sigma * _sigma * timeRemaining
            + (2.0 / _gamma) * Math.Log(1.0 + _gamma / _k);
        optimalSpread = Math.Max(optimalSpread, 0.01);

        double bidPrice = Math.Round(reservationPrice - optimalSpread / 2, 2);
        double askPrice = Math.Round(reservationPrice + optimalSpread / 2, 2);

        var bid = _book.SubmitOrder(OrderSide.Buy, OrderType.Limit, bidPrice, _orderSize);
        var ask = _book.SubmitOrder(OrderSide.Sell, OrderType.Limit, askPrice, _orderSize);

        _cash -= bid.FilledQuantity * bidPrice;
        _position += bid.FilledQuantity;
        _cash += ask.FilledQuantity * askPrice;
        _position -= ask.FilledQuantity;

        double mtmPnl = _cash - _initialCash + _position * midPrice;
        _pnlHistory.Add(mtmPnl);
        _midPriceHistory.Add(midPrice);
        _spreadHistory.Add(optimalSpread);
    }

    public void PrintStats()
    {
        if (_pnlHistory.Count == 0) { Console.WriteLine("No data collected."); return; }
        Console.WriteLine($"\n=== AVELLANEDA-STOIKOV STATS ===");
        Console.WriteLine($"Final PnL:    ${_pnlHistory.Last():F2}");
        Console.WriteLine($"Max PnL:      ${_pnlHistory.Max():F2}");
        Console.WriteLine($"Min PnL:      ${_pnlHistory.Min():F2}");
        Console.WriteLine($"Avg Spread:   ${_spreadHistory.Average():F4}");
        Console.WriteLine($"Position:     {_position} shares");
        Console.WriteLine($"================================\n");
    }
}

public class AlpacaOrderBook
{
    private static readonly HttpClient _client = new HttpClient();

    public AlpacaOrderBook(string apiKey, string apiSecret)
    {
        _client.DefaultRequestHeaders.Clear();
        _client.DefaultRequestHeaders.Add("APCA-API-KEY-ID", apiKey);
        _client.DefaultRequestHeaders.Add("APCA-API-SECRET-KEY", apiSecret);
    }

    public async Task<(List<(double, int)> bids, List<(double, int)> asks)> GetOrderBook(string symbol)
    {
        string url = $"https://data.alpaca.markets/v2/stocks/{symbol}/quotes/latest";
        var response = await _client.GetStringAsync(url);
        var json = JsonDocument.Parse(response);
        var quote = json.RootElement.GetProperty("quote");

        double bidPrice = quote.GetProperty("bp").GetDouble();
        double askPrice = quote.GetProperty("ap").GetDouble();
        int bidSize = quote.GetProperty("bs").GetInt32();
        int askSize = quote.GetProperty("as").GetInt32();

        var bids = new List<(double, int)> { (bidPrice, bidSize) };
        var asks = new List<(double, int)> { (askPrice, askSize) };

        return (bids, asks);
    }
}

public class OrderFlowSimulator
{
    private Random _rng;
    private OrderBook _book;

    public OrderFlowSimulator(OrderBook book, int seed = 42)
    {
        _book = book;
        _rng = new Random(seed);
    }

    public double SimulateStep(double currentPrice, double volatility = 0.02)
    {
        double priceMove = ((_rng.NextDouble() * 2) - 1) * volatility;
        double newPrice = Math.Round(currentPrice + priceMove, 2);

        int orderSize = _rng.Next(10, 100);
        if (_rng.NextDouble() > 0.5)
            _book.SubmitOrder(OrderSide.Buy, OrderType.Market, 0, orderSize);
        else
            _book.SubmitOrder(OrderSide.Sell, OrderType.Market, 0, orderSize);

        return newPrice;
    }
}

// Main
public class Program
{
    public static async Task Main(string[] args)
    {
        Console.WriteLine("Order Book Simulation — Live Alpaca Data + Avellaneda-Stoikov\n");

        var alpaca = new AlpacaOrderBook(Config.API_KEY, Config.API_SECRET);
        var book = new OrderBook();
        var asMM = new AvellanedaStoikovMM(book, initialCash: 100000,
                        gamma: 0.1, sigma: 0.05, k: 10.0, T: 1.0, orderSize: 20);

        var pnlLog = new List<string> { "step,mid_price,pnl,spread" };

        Console.WriteLine($"Fetching live {Config.SYMBOL} order book data from Alpaca...\n");

        for (int i = 0; i < Config.STEPS; i++)
        {
            try
            {
                var (bids, asks) = await alpaca.GetOrderBook(Config.SYMBOL);

                double bestBid = bids[0].Item1;
                double bestAsk = asks[0].Item1;
                double mid = Math.Round((bestBid + bestAsk) / 2, 2);
                double spread = bestAsk - bestBid;

                book.SubmitOrder(OrderSide.Buy, OrderType.Limit, bestBid, bids[0].Item2);
                book.SubmitOrder(OrderSide.Sell, OrderType.Limit, bestAsk, asks[0].Item2);

                double t = (double)i / Config.STEPS;
                asMM.Quote(mid, t);

                double pnl = asMM.PnlHistory.Last();
                double asSpread = asMM.SpreadHistory.Last();

                Console.WriteLine($"Step {i:D3} | Bid: {bestBid:F2} | Ask: {bestAsk:F2} | Mid: {mid:F2} | Spread: {spread:F4} | PnL: ${pnl:F2}");
                pnlLog.Add($"{i},{mid:F2},{pnl:F2},{asSpread:F4}");

                await Task.Delay(2000);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Step {i} error: {ex.Message}");
            }
        }

        System.IO.File.WriteAllLines("live_market_maker.csv", pnlLog);
        asMM.PrintStats();
        Console.WriteLine("Saved to live_market_maker.csv");
    }
}