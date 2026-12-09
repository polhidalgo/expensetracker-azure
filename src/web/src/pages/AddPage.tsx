import { useRef, useState } from "react";
import { Link, useNavigate } from "react-router";
import { format } from "date-fns";
import { api } from "../lib/api";
import { CATEGORIES, getCategoryMeta } from "../lib/categories";
import Icon, { IconTile } from "../components/Icon";
import { Banner, Group, Row, Segmented, Spinner } from "../components/ui";

type Tab = "manual" | "photo" | "screenshot";

// Local date of the device; toISOString() is UTC and gives yesterday before 10:00 in Brisbane
const todayStr = () => format(new Date(), "yyyy-MM-dd");

const TABS: { value: Tab; label: string }[] = [
  { value: "manual", label: "Manual" },
  { value: "photo", label: "Photo" },
  { value: "screenshot", label: "Screenshot" },
];

/** Width that hugs the typed amount so the "$" stays next to it. */
function amountWidth(value: string) {
  const text = value || "0.00";
  const narrow = (text.match(/[.,]/g) ?? []).length;
  return `calc(${Math.min(text.length - narrow, 8)}ch + ${narrow * 0.4}ch + 4px)`;
}

export default function AddPage() {
  const navigate = useNavigate();
  const [tab, setTab] = useState<Tab>("manual");
  const [saving, setSaving] = useState(false);
  const [analyzing, setAnalyzing] = useState(false);
  const [error, setError] = useState("");
  const [analyzed, setAnalyzed] = useState(false);
  const fileRef = useRef<HTMLInputElement>(null);

  const [category, setCategory] = useState("");
  const [price, setPrice] = useState("");
  const [date, setDate] = useState(todayStr());
  const [description, setDescription] = useState("");

  async function analyzeImage(file: File) {
    setAnalyzing(true);
    setError("");
    setAnalyzed(false);
    try {
      const data = await api.analyze(file);
      setCategory(data.category);
      setPrice(String(data.price));
      setDate(data.date);
      setAnalyzed(true);
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Unexpected error");
    } finally {
      setAnalyzing(false);
    }
  }

  function handleFileChange(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (file) analyzeImage(file);
  }

  async function submit(e?: React.FormEvent) {
    e?.preventDefault();
    if (!category || !price || !date) {
      setError("Category, price and date are required");
      return;
    }
    setSaving(true);
    setError("");
    try {
      await api.createExpense({
        category,
        price: parseFloat(price),
        date,
        description: description || undefined,
        entryType: tab,
      });
      navigate("/");
    } catch (e: unknown) {
      setError(e instanceof Error ? e.message : "Failed to save expense");
      setSaving(false);
    }
  }

  function resetForm() {
    setCategory("");
    setPrice("");
    setDate(todayStr());
    setDescription("");
    setError("");
    setAnalyzed(false);
    if (fileRef.current) fileRef.current.value = "";
  }

  const showForm = tab === "manual" || analyzed;
  const canSave = !saving && !!category && !!price;
  const isKnownCategory = CATEGORIES.some((c) => c.label === category);

  return (
    <div className="-mx-4 -mt-[calc(env(safe-area-inset-top)+20px)] min-h-dvh animate-sheet-up bg-bg">
      {/* Sheet navigation bar */}
      <header className="sticky top-0 z-40 grid grid-cols-[1fr_auto_1fr] items-center bg-bar px-4 pb-2 pt-[calc(env(safe-area-inset-top)+10px)] backdrop-blur-xl backdrop-saturate-150">
        <Link to="/" className="justify-self-start py-2 text-[17px] text-tint">Cancel</Link>
        <h1 className="text-[17px] font-semibold">New Expense</h1>
        <button
          type="button"
          onClick={() => submit()}
          disabled={!canSave || !showForm}
          className="justify-self-end py-2 text-[17px] font-semibold text-tint disabled:opacity-30"
        >
          {saving ? "Saving…" : "Add"}
        </button>
      </header>

      <div className="mx-auto flex max-w-xl flex-col gap-6 px-4 pb-[calc(env(safe-area-inset-bottom)+32px)] pt-2">
        <Segmented label="Entry method" options={TABS} value={tab} onChange={(t) => { setTab(t); resetForm(); }} />

        {/* Image picker */}
        {(tab === "photo" || tab === "screenshot") && !analyzed && (
          <button
            type="button"
            onClick={() => !analyzing && fileRef.current?.click()}
            className="pressable flex flex-col items-center gap-3 rounded-[22px] bg-card px-5 py-7 text-center"
            aria-busy={analyzing}
          >
            <input
              ref={fileRef}
              type="file"
              accept="image/*"
              capture={tab === "photo" ? "environment" : undefined}
              className="hidden"
              onChange={handleFileChange}
            />
            <span className="flex h-16 w-16 items-center justify-center rounded-[18px] bg-tint-soft text-tint">
              {analyzing ? <Spinner className="h-7 w-7" /> : <Icon name={tab === "photo" ? "camera" : "photo"} size={32} strokeWidth={1.8} />}
            </span>
            {analyzing ? (
              <>
                <span className="text-[17px] font-semibold">Analyzing image…</span>
                <span className="text-[15px] text-label2">AI is extracting the data</span>
              </>
            ) : (
              <>
                <span className="text-[17px] font-semibold">
                  {tab === "photo" ? "Take a Photo of the Receipt" : "Choose a Screenshot"}
                </span>
                <span className="text-[15px] text-label2">
                  {tab === "photo" ? "Opens the camera" : "From your photo library"}
                </span>
                <span className="rounded-xl bg-tint-soft px-2.5 py-1 text-[13px] font-semibold text-tint">
                  AI reads category, price and date
                </span>
              </>
            )}
          </button>
        )}

        {analyzed && (
          <Banner tone="good">
            <div className="flex items-center gap-3">
              <Icon name="check" size={20} strokeWidth={2.4} />
              <div className="flex-1">
                <p className="font-semibold">Image analyzed</p>
                <p className="text-[13px] opacity-80">Review the details below.</p>
              </div>
              <button type="button" onClick={resetForm} className="text-[15px] font-semibold text-tint">Retake</button>
            </div>
          </Banner>
        )}

        {error && (
          <Banner tone="bad">
            <div className="flex items-center gap-3"><Icon name="warning" size={20} /><span>{error}</span></div>
          </Banner>
        )}

        {showForm && (
          <form onSubmit={submit} className="flex animate-fade-up flex-col gap-6">
            {/* Amount */}
            <div className="flex flex-col items-center gap-1 py-1.5">
              <label htmlFor="amount" className="text-[13px] font-medium text-label2">Amount (AUD)</label>
              <div className="flex items-start justify-center gap-0.5">
                <span className="mt-2 text-[34px] font-semibold text-label2">$</span>
                <input
                  id="amount"
                  type="number"
                  inputMode="decimal"
                  value={price}
                  onChange={(e) => setPrice(e.target.value)}
                  placeholder="0.00"
                  step="0.01"
                  min="0"
                  required
                  style={{ width: amountWidth(price) }}
                  className="bg-transparent p-0 text-left text-[64px] font-bold tracking-[-0.03em] outline-none placeholder:text-label2/40"
                />
              </div>
            </div>

            {/* Category */}
            <section className="flex flex-col gap-2">
              <h2 className="px-4 text-[13px] uppercase tracking-[0.02em] text-label2">Category</h2>
              <div role="radiogroup" aria-label="Category" className="grid grid-cols-3 gap-x-1 gap-y-3.5 rounded-[22px] bg-card px-2 py-4">
                {CATEGORIES.map((cat) => {
                  const on = category === cat.label;
                  return (
                    <button
                      key={cat.label}
                      type="button"
                      role="radio"
                      aria-checked={on}
                      onClick={() => setCategory(cat.label)}
                      className="pressable flex flex-col items-center gap-1.5 p-0.5"
                    >
                      <span
                        className="rounded-full transition-shadow"
                        style={{ boxShadow: on ? `0 0 0 3px var(--ios-card), 0 0 0 5.5px ${cat.color}` : "none" }}
                      >
                        <IconTile name={cat.icon} color={cat.color} size={52} round />
                      </span>
                      <span className={`max-w-full truncate text-xs ${on ? "font-semibold" : "text-label3"}`}>{cat.label}</span>
                    </button>
                  );
                })}
              </div>
            </section>

            {/* Details */}
            <Group header="Details">
              <Row icon={<IconTile name={category ? getCategoryMeta(category).icon : "tag"} color={category ? getCategoryMeta(category).color : "#8E8E93"} />}>
                <label htmlFor="custom-cat" className="text-[17px]">Category</label>
                <input
                  id="custom-cat"
                  type="text"
                  value={category}
                  onChange={(e) => setCategory(e.target.value)}
                  placeholder="Or type one"
                  className={`min-w-0 flex-1 bg-transparent text-right text-[17px] outline-none ${isKnownCategory ? "text-label2" : ""}`}
                />
              </Row>
              <Row icon={<IconTile name="calendar" color="#FF3B30" />}>
                <label htmlFor="date" className="flex-1 text-[17px]">Date</label>
                <input
                  id="date"
                  type="date"
                  value={date}
                  onChange={(e) => setDate(e.target.value)}
                  required
                  className="rounded-lg bg-fill-strong px-2.5 py-1.5 text-[17px] outline-none"
                />
              </Row>
              <Row icon={<IconTile name="pencil" color="#FF9500" />}>
                <label htmlFor="note" className="text-[17px]">Note</label>
                <input
                  id="note"
                  type="text"
                  value={description}
                  onChange={(e) => setDescription(e.target.value)}
                  placeholder="Optional"
                  className="min-w-0 flex-1 bg-transparent text-right text-[17px] outline-none"
                />
              </Row>
            </Group>

            <button
              type="submit"
              disabled={!canSave}
              className="pressable flex h-[52px] items-center justify-center gap-2 rounded-full bg-tint text-[17px] font-semibold text-white disabled:opacity-30"
            >
              {saving ? <><Spinner className="h-4 w-4" /> Saving…</> : "Save Expense"}
            </button>
          </form>
        )}
      </div>
    </div>
  );
}
