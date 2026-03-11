# Order Book Simulation & Market Making (C#)

Built a limit order book matching engine from scratch in C#, then implemented two market making strategies — a simple symmetric spread strategy and the Avellaneda-Stoikov optimal market making model. Connected to live Alpaca market data.

## What it does
- Full price-time priority matching engine with limit and market orders
- Simple market maker: quotes fixed spread around mid price
- Avellaneda-Stoikov: dynamically adjusts quotes based on inventory and volatility to minimize risk
- Connects to Alpaca API for live AAPL order book data
- Exports PnL to CSV for analysis

## Results (200-step simulation)
| Strategy | Final PnL | Sharpe |
|---|---|---|
| Simple MM | $3.50 | 0.96 |
| Avellaneda-Stoikov | live data | — |

The simple strategy captured spread but accumulated inventory risk. AS model skews quotes based on position to stay balanced.

## Stack
C#, .NET 10, Alpaca Markets API