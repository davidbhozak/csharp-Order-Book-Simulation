import pandas as pd
import matplotlib.pyplot as plt
import numpy as np

# Load PnL data from C# simulation
df = pd.read_csv("/Users/davidhozak/c#algo/Order Book Simulation/market_maker_pnl.csv")

fig, axes = plt.subplots(3, 1, figsize=(14, 12))

# PnL over time
axes[0].plot(df["step"], df["pnl"], linewidth=2, color="green")
axes[0].axhline(0, color="black", linestyle="--", linewidth=1)
axes[0].fill_between(df["step"], df["pnl"], 0, 
                     where=df["pnl"] >= 0, alpha=0.3, color="green", label="Profit")
axes[0].fill_between(df["step"], df["pnl"], 0,
                     where=df["pnl"] < 0, alpha=0.3, color="red", label="Loss")
axes[0].set_title("Market Maker PnL Over Time")
axes[0].set_ylabel("PnL ($)")
axes[0].legend()
axes[0].grid(True, alpha=0.3)

# Mid price over time
axes[1].plot(df["step"], df["mid_price"], linewidth=2, color="blue")
axes[1].set_title("Mid Price Over Time")
axes[1].set_ylabel("Price ($)")
axes[1].grid(True, alpha=0.3)

# PnL distribution
axes[2].hist(df["pnl"], bins=30, color="purple", alpha=0.7, edgecolor="black")
axes[2].axvline(df["pnl"].mean(), color="red", linestyle="--", 
                linewidth=2, label=f"Mean: ${df['pnl'].mean():.2f}")
axes[2].axvline(0, color="black", linestyle="--", linewidth=1)
axes[2].set_title("PnL Distribution")
axes[2].set_xlabel("PnL ($)")
axes[2].set_ylabel("Frequency")
axes[2].legend()
axes[2].grid(True, alpha=0.3)

plt.suptitle("Order Book Simulation — Market Making Strategy", fontsize=14)
plt.tight_layout()
plt.savefig("/Users/davidhozak/c#algo/Order Book Simulation/market_maker_analysis.png")
plt.show()

print(f"Summary:")
print(f"  Final PnL:  ${df['pnl'].iloc[-1]:.2f}")
print(f"  Max PnL:    ${df['pnl'].max():.2f}")
print(f"  Min PnL:    ${df['pnl'].min():.2f}")
print(f"  Volatility: ${df['pnl'].std():.2f}")
print(f"  Sharpe:     {df['pnl'].mean() / df['pnl'].std():.3f}")