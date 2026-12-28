"""Draws the charts of docs/research/revenue-management.md from rm-results.csv.

    python3 -m pip install matplotlib   # once, in any virtual environment
    python3 docs/research/rm-plots.py
"""
import csv
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402

HERE = Path(__file__).parent
POLICIES = [("Fcfs", "FCFS"), ("Littlewood", "Littlewood"), ("EmsrB", "EMSR-b tĩnh"),
            ("EmsrBReoptimized", "EMSR-b tính lại"), ("Hindsight", "Biết trước")]
ORDERS = [("LowBeforeHigh", "Thấp trước, cao sau"), ("Interleaved", "Xen kẽ")]
COLORS = {"Fcfs": "#8a8f98", "Littlewood": "#2f7fc1", "EmsrB": "#d1495b", "EmsrBReoptimized": "#e0912f",
          "Hindsight": "#3a9e6a"}
MARKERS = {"Littlewood": "o", "EmsrB": "s", "EmsrBReoptimized": "^"}
BAR = 0.16


def rows():
    with open(HERE / "rm-results.csv", encoding="utf-8") as f:
        return list(csv.DictReader(f))


def pick(data, group, order, policy):
    return [r for r in data if r["group"] == group and r["order"] == order and r["policy"] == policy]


def revenue_by_policy(data):
    """Each policy's revenue as % of hindsight, for the real departures and the synthetic base."""
    scenarios = [r["scenario"] for r in pick(data, "real", "LowBeforeHigh", "Fcfs")] + ["Tổng hợp (base)"]
    fig, axes = plt.subplots(1, 2, figsize=(12, 4.5), sharey=True)
    for ax, (order, title) in zip(axes, ORDERS):
        bars(ax, data, order, POLICIES)
        ax.set_xticks(range(len(scenarios)), scenarios, rotation=20, ha="right", fontsize=8)
        ax.set_title(f"Khách đến: {title}")
    axes[0].set_ylabel("Doanh thu, % so với biết trước (KTC 95%)")
    handles, labels = axes[0].get_legend_handles_labels()
    fig.legend(handles, labels, loc="lower center", ncol=len(POLICIES), fontsize=9)
    fig.tight_layout(rect=(0, 0.07, 1, 1))
    save(fig, "rm-revenue-by-policy.png", layout=False)


def bars(ax, data, order, policies):
    width = 0.8 / len(policies)
    for k, (policy, label) in enumerate(policies):
        picked = pick(data, "real", order, policy) + pick(data, "synthetic", order, policy)
        xs = [i + (k - (len(policies) - 1) / 2) * width for i in range(len(picked))]
        ax.bar(xs, [float(r["pct_of_hindsight"]) for r in picked], width, label=label, color=COLORS[policy],
               yerr=[float(r["pct_of_hindsight_ci95"]) for r in picked], capsize=2)
    ax.set_ylim(80, 101)
    ax.grid(axis="y", alpha=0.3)


def static_vs_reoptimized(data):
    """Interleaved arrivals: static and re-optimised EMSR-b per scenario, and the uplift as K grows."""
    fig, (left, right) = plt.subplots(1, 2, figsize=(12, 4.5), gridspec_kw={"width_ratios": [3, 2]})
    chosen = [POLICIES[0], POLICIES[2], POLICIES[3], POLICIES[4]]
    bars(left, data, "Interleaved", chosen)
    scenarios = [r["scenario"] for r in pick(data, "real", "Interleaved", "Fcfs")] + ["Tổng hợp (base)"]
    left.set_xticks(range(len(scenarios)), scenarios, rotation=20, ha="right", fontsize=8)
    left.set_title("Khách đến xen kẽ, K = 10")
    left.set_ylabel("Doanh thu, % so với biết trước (KTC 95%)")
    left.legend(fontsize=8, loc="upper center", bbox_to_anchor=(0.5, -0.2), ncol=len(chosen))
    for order, title in ORDERS:
        for policy, label in POLICIES[2:4]:
            picked = pick(data, "checkpoints", order, policy)
            right.errorbar([int(r["scenario"]) for r in picked], [float(r["uplift_vs_fcfs_pct"]) for r in picked],
                           yerr=[float(r["uplift_ci95"]) for r in picked], marker=MARKERS[policy], capsize=3,
                           color=COLORS[policy], linestyle="-" if order == "LowBeforeHigh" else "--",
                           label=f"{label} · {title}")
    right.axhline(0, color="black", linewidth=0.8)
    right.set_xscale("log")
    right.set_xticks([1, 5, 10, 30], ["1", "5", "10", "30"])
    right.set_xlabel("Số mốc tính lại K (tổng hợp base)")
    right.set_ylabel("% doanh thu tăng so với FCFS")
    right.grid(alpha=0.3)
    right.legend(fontsize=7)
    save(fig, "rm-static-vs-reoptimized.png")


def uplift_by(data, group, xlabel, file):
    """% uplift over FCFS of Littlewood and EMSR-b along one sensitivity axis, both arrival orders."""
    fig, ax = plt.subplots(figsize=(7, 4.5))
    for order, title in ORDERS:
        for policy, label in POLICIES[1:4]:
            picked = pick(data, group, order, policy)
            xs = [float(r["scenario"]) for r in picked]
            ax.errorbar(xs, [float(r["uplift_vs_fcfs_pct"]) for r in picked],
                        yerr=[float(r["uplift_ci95"]) for r in picked], marker=MARKERS[policy], capsize=3,
                        color=COLORS[policy], linestyle="-" if order == "LowBeforeHigh" else "--",
                        label=f"{label} · {title}")
    ax.axhline(0, color="black", linewidth=0.8)
    ax.set_xlabel(xlabel)
    ax.set_ylabel("% doanh thu tăng so với FCFS (KTC 95%)")
    ax.grid(alpha=0.3)
    ax.legend(fontsize=8)
    save(fig, file)


def save(fig, name, layout=True):
    if layout:
        fig.tight_layout()
    fig.savefig(HERE / name, dpi=150, bbox_inches="tight")
    plt.close(fig)


if __name__ == "__main__":
    results = rows()
    revenue_by_policy(results)
    static_vs_reoptimized(results)
    uplift_by(results, "price_ratio", "Giá hạng thấp nhất / giá hạng cao nhất", "rm-uplift-by-price-ratio.png")
    uplift_by(results, "demand_level", "Nhu cầu kỳ vọng / số chỗ", "rm-uplift-by-demand.png")
