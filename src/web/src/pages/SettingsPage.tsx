import { useEffect, useState } from "react";
import { useNavigate } from "react-router";
import { api } from "../lib/api";
import { useApi } from "../lib/useApi";
import { CATEGORIES } from "../lib/categories";
import type { Frequency } from "../lib/types";
import PageState from "../components/PageState";

const INPUT_STYLE = {
  background: "#111111",
  border: "1px solid #2a2a2a",
  color: "#f5f5f5",
  borderRadius: "12px",
  outline: "none",
};

const FREQ_LABELS: Record<Frequency, string> = { biweekly: "Biweekly", monthly: "Monthly" };
const FREQ_WEEKLY: Record<Frequency, (a: number) => number> = {
  biweekly: (a) => a / 2,
  monthly: (a) => (a * 12) / 52,
};

function ErrorBox({ message }: { message: string }) {
  return (
    <div className="rounded-xl px-4 py-3 flex items-center gap-2 border" style={{ background: "rgba(239,68,68,0.08)", borderColor: "rgba(239,68,68,0.2)" }}>
      <span>⚠️</span><p className="text-sm" style={{ color: "#f87171" }}>{message}</p>
    </div>
  );
}

export default function SettingsPage() {
  const navigate = useNavigate();
  const { data, error, reload } = useApi(async () => {
    const [settings, recurring] = await Promise.all([api.settings(), api.recurring()]);
    return { weeklyBudget: settings.weeklyBudget, recurring };
  });

  // Budget form
  const [budget, setBudget] = useState("");
  const [saved, setSaved] = useState(false);
  const [budgetError, setBudgetError] = useState("");
  const [savingBudget, setSavingBudget] = useState(false);

  // Recurring form
  const [recName, setRecName] = useState("");
  const [recAmount, setRecAmount] = useState("");
  const [recFreq, setRecFreq] = useState<Frequency>("monthly");
  const [recCategory, setRecCategory] = useState("Utilities");
  const [recError, setRecError] = useState("");
  const [savingRec, setSavingRec] = useState(false);
  const [deleting, setDeleting] = useState<string | null>(null);

  useEffect(() => {
    if (data && budget === "") setBudget(String(data.weeklyBudget));
  }, [data, budget]);

  if (!data) return <PageState error={error} onRetry={reload} />;

  async function handleBudgetSubmit(e: React.FormEvent) {
    e.preventDefault();
    const value = parseFloat(budget);
    if (isNaN(value) || value <= 0) { setBudgetError("Please enter a valid budget"); return; }
    setBudgetError("");
    setSavingBudget(true);
    try {
      await api.updateBudget(value);
      setSaved(true);
      setTimeout(() => navigate("/"), 1500);
    } catch (err) {
      setBudgetError(err instanceof Error ? err.message : "Failed to save");
      setSavingBudget(false);
    }
  }

  async function handleAddRecurring(e: React.FormEvent) {
    e.preventDefault();
    const amount = parseFloat(recAmount);
    if (!recName || isNaN(amount) || amount <= 0) { setRecError("Name and amount are required"); return; }
    setRecError("");
    setSavingRec(true);
    try {
      await api.createRecurring({ name: recName, amount, frequency: recFreq, category: recCategory });
      setRecName(""); setRecAmount(""); setRecFreq("monthly"); setRecCategory("Utilities");
      await reload();
    } catch (err) {
      setRecError(err instanceof Error ? err.message : "Failed to save");
    } finally {
      setSavingRec(false);
    }
  }

  async function handleDelete(id: string) {
    setDeleting(id);
    try {
      await api.deleteRecurring(id);
      await reload();
    } finally {
      setDeleting(null);
    }
  }

  return (
    <div className="space-y-5 animate-fade-in">
      <div>
        <h1 className="text-2xl font-bold text-white">Settings</h1>
        <p className="text-sm text-zinc-600 mt-0.5">Budget and fixed expenses</p>
      </div>

      <div className="rounded-2xl border p-5 animate-slide-up" style={{ background: "#1a1a1a", borderColor: "#2a2a2a" }}>
        <div className="space-y-8">
          {/* Budget */}
          <section>
            <p className="text-[10px] font-bold text-zinc-500 uppercase tracking-widest mb-4">Weekly budget</p>
            <form onSubmit={handleBudgetSubmit} className="space-y-4">
              <div className="relative">
                <span className="absolute left-4 top-1/2 -translate-y-1/2 font-bold text-lg text-zinc-600">$</span>
                <input
                  type="number" value={budget} onChange={(e) => setBudget(e.target.value)} step="0.01" min="0" required
                  className="w-full text-2xl font-bold pl-9 pr-4 py-3.5 focus:ring-2 focus:ring-blue-500" style={INPUT_STYLE}
                />
              </div>
              {budgetError && <ErrorBox message={budgetError} />}
              {saved && (
                <div className="rounded-xl px-4 py-3 flex items-center gap-2 border" style={{ background: "rgba(34,197,94,0.08)", borderColor: "rgba(34,197,94,0.2)" }}>
                  <span>✓</span><p className="text-sm font-semibold" style={{ color: "#4ade80" }}>Saved</p>
                </div>
              )}
              <button
                type="submit" disabled={savingBudget}
                className="w-full text-white font-bold py-3.5 rounded-2xl transition-all disabled:opacity-30 text-base"
                style={{ background: savingBudget ? "#1a1a1a" : "#3b82f6", boxShadow: savingBudget ? "none" : "0 4px 24px rgba(59,130,246,0.3)" }}
              >
                {savingBudget ? "Saving..." : "Save budget"}
              </button>
            </form>
          </section>

          {/* Recurring expenses */}
          <section>
            <p className="text-[10px] font-bold text-zinc-500 uppercase tracking-widest mb-4">Fixed Expenses</p>

            {data.recurring.length > 0 && (
              <ul className="space-y-2 mb-5">
                {data.recurring.map((r) => (
                  <li key={r.id} className="flex items-center gap-3 px-4 py-3 rounded-2xl border" style={{ background: "#111111", borderColor: "#2a2a2a", opacity: deleting === r.id ? 0.4 : 1 }}>
                    <div className="flex-1 min-w-0">
                      <div className="flex items-center gap-2">
                        <p className="text-sm font-semibold text-white truncate">{r.name}</p>
                        <span className="text-[10px] font-bold px-2 py-0.5 rounded-full border" style={{ background: "rgba(59,130,246,0.1)", color: "#60a5fa", borderColor: "rgba(59,130,246,0.2)" }}>
                          {FREQ_LABELS[r.frequency]}
                        </span>
                      </div>
                      <p className="text-xs text-zinc-600 mt-0.5">
                        ${r.amount.toFixed(2)} · ~${FREQ_WEEKLY[r.frequency](r.amount).toFixed(2)}/week · {r.category}
                      </p>
                    </div>
                    <button
                      type="button" onClick={() => handleDelete(r.id)} disabled={deleting !== null}
                      className="w-8 h-8 flex items-center justify-center rounded-full text-zinc-700 hover:text-red-400 hover:bg-red-500/10 transition-all"
                    >
                      <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round">
                        <line x1="18" y1="6" x2="6" y2="18" /><line x1="6" y1="6" x2="18" y2="18" />
                      </svg>
                    </button>
                  </li>
                ))}
              </ul>
            )}

            <form onSubmit={handleAddRecurring} className="space-y-3 pt-3 border-t" style={{ borderColor: "#2a2a2a" }}>
              <p className="text-xs font-semibold text-zinc-600">Add fixed expense</p>
              <input
                type="text" value={recName} onChange={(e) => setRecName(e.target.value)} placeholder="Name (e.g. Rent)"
                className="w-full text-sm px-4 py-3 focus:ring-2 focus:ring-blue-500" style={INPUT_STYLE}
              />
              <div className="flex gap-2">
                <div className="relative flex-1">
                  <span className="absolute left-3 top-1/2 -translate-y-1/2 text-zinc-600 font-bold">$</span>
                  <input
                    type="number" value={recAmount} onChange={(e) => setRecAmount(e.target.value)} placeholder="0.00" step="0.01" min="0"
                    className="w-full text-base font-bold pl-7 pr-3 py-3 focus:ring-2 focus:ring-blue-500" style={INPUT_STYLE}
                  />
                </div>
                <select
                  value={recFreq} onChange={(e) => setRecFreq(e.target.value as Frequency)}
                  className="flex-1 text-sm px-3 py-3 focus:ring-2 focus:ring-blue-500" style={INPUT_STYLE}
                >
                  <option value="biweekly">Biweekly</option>
                  <option value="monthly">Monthly</option>
                </select>
              </div>
              <select
                value={recCategory} onChange={(e) => setRecCategory(e.target.value)}
                className="w-full text-sm px-4 py-3 focus:ring-2 focus:ring-blue-500" style={INPUT_STYLE}
              >
                {CATEGORIES.map((c) => <option key={c.label} value={c.label}>{c.icon} {c.label}</option>)}
              </select>
              {recError && <ErrorBox message={recError} />}
              <button
                type="submit" disabled={savingRec}
                className="w-full text-white font-bold py-3 rounded-2xl transition-all disabled:opacity-30 text-sm"
                style={{ background: "#1a1a1a", border: "1px solid #2a2a2a" }}
              >
                {savingRec ? "Saving..." : "+ Add fixed expense"}
              </button>
            </form>
          </section>
        </div>
      </div>

      <div className="space-y-2 animate-slide-up stagger-2">
        {[
          { icon: "📅", text: "Budget runs Monday to Sunday" },
          { icon: "🔄", text: "Resets automatically each week" },
          { icon: "🤖", text: "Images are analyzed by AI and not stored" },
        ].map((item) => (
          <div key={item.icon} className="flex items-center gap-3 rounded-2xl px-4 py-3 border" style={{ background: "#1a1a1a", borderColor: "#2a2a2a" }}>
            <span className="text-lg">{item.icon}</span>
            <p className="text-xs text-zinc-600">{item.text}</p>
          </div>
        ))}
      </div>

      {/* App Service Authentication endpoint (only exists in Azure) */}
      <a
        href="/.auth/logout?post_logout_redirect_uri=/"
        className="block text-center text-xs text-zinc-600 hover:text-zinc-400 py-2 transition-colors"
      >
        Sign out
      </a>
    </div>
  );
}
