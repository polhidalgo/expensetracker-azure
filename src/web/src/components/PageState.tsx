/** Loading spinner or error with retry. The free database can take a few seconds to wake up. */
export default function PageState({ error, onRetry }: { error: string | null; onRetry: () => void }) {
  if (error) {
    return (
      <div className="flex flex-col items-center justify-center py-20 text-center animate-scale-in">
        <div
          className="w-16 h-16 rounded-3xl flex items-center justify-center mb-4 text-3xl border"
          style={{ background: "#1a1a1a", borderColor: "#2a2a2a" }}
        >
          ⚠️
        </div>
        <p className="text-zinc-400 font-semibold mb-1">Couldn't load data</p>
        <p className="text-zinc-600 text-sm mb-5 max-w-xs">{error}</p>
        <button
          onClick={onRetry}
          className="bg-blue-500 hover:bg-blue-600 active:scale-95 text-white text-sm font-semibold px-5 py-2.5 rounded-xl transition-all"
        >
          Try again
        </button>
      </div>
    );
  }

  return (
    <div className="flex flex-col items-center justify-center py-24 gap-3 animate-fade-in">
      <div className="w-10 h-10 border-4 border-blue-900 border-t-blue-500 rounded-full animate-spin" />
      <p className="text-xs text-zinc-600">Loading…</p>
    </div>
  );
}
