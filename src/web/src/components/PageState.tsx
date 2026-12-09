import Icon from "./Icon";
import { Spinner } from "./ui";

/** Loading spinner or error with retry. The free database can take a few seconds to wake up. */
export default function PageState({ error, onRetry }: { error: string | null; onRetry: () => void }) {
  if (error) {
    return (
      <div className="flex animate-fade-up flex-col items-center justify-center px-6 py-24 text-center">
        <span className="mb-4 flex h-16 w-16 items-center justify-center rounded-[18px] bg-bad-soft text-bad">
          <Icon name="warning" size={30} />
        </span>
        <p className="mb-1 text-[17px] font-semibold">Couldn't load data</p>
        <p className="mb-5 max-w-xs text-[15px] text-label2">{error}</p>
        <button
          onClick={onRetry}
          className="pressable h-11 rounded-full bg-tint px-6 text-[17px] font-semibold text-white"
        >
          Try Again
        </button>
      </div>
    );
  }

  return (
    <div className="flex flex-col items-center justify-center gap-3 py-32 text-label2" role="status">
      <Spinner />
      <p className="text-[13px]">Loading…</p>
    </div>
  );
}

/** Centered empty state with an icon. */
export function EmptyState({ icon, title, text, children }: { icon: React.ReactNode; title: string; text: string; children?: React.ReactNode }) {
  return (
    <div className="flex animate-fade-up flex-col items-center justify-center px-6 py-14 text-center">
      <span className="mb-4 flex h-16 w-16 items-center justify-center rounded-[18px] bg-tint-soft text-tint">{icon}</span>
      <p className="mb-1 text-[17px] font-semibold">{title}</p>
      <p className="mb-5 text-[15px] text-label2">{text}</p>
      {children}
    </div>
  );
}
