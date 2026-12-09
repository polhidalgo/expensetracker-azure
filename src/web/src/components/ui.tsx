import type { ReactNode } from "react";

/** Large title header used at the top of each tab, as in Apple's own apps. */
export function LargeTitle({ eyebrow, title, right }: { eyebrow?: string; title: string; right?: ReactNode }) {
  return (
    <header className="flex items-end justify-between gap-3 px-1">
      <div className="min-w-0">
        {eyebrow && (
          <p className="mb-0.5 text-[13px] font-semibold uppercase tracking-[0.02em] text-label2">{eyebrow}</p>
        )}
        <h1 className="text-[34px] font-bold leading-[41px] tracking-[-0.02em]">{title}</h1>
      </div>
      {right}
    </header>
  );
}

/** Bold section heading (Health / Fitness style) with an optional action on the right. */
export function SectionTitle({ children, action }: { children: ReactNode; action?: ReactNode }) {
  return (
    <div className="flex items-baseline justify-between px-1">
      <h2 className="text-[22px] font-bold tracking-[-0.01em]">{children}</h2>
      {action}
    </div>
  );
}

/** Inset grouped list section (Settings style): small caps header, rounded card, footnote. */
export function Group({ header, footer, children, id }: { header?: string; footer?: ReactNode; children: ReactNode; id?: string }) {
  return (
    <section id={id} className="flex flex-col gap-[7px]">
      {header && <h2 className="px-4 text-[13px] uppercase tracking-[0.02em] text-label2">{header}</h2>}
      <div className="overflow-hidden rounded-[22px] bg-card">{children}</div>
      {footer && <p className="px-4 text-[13px] leading-[18px] text-label2">{footer}</p>}
    </section>
  );
}

/** One row of a grouped list. `icon` sits outside the separator, like iOS. */
export function Row({ icon, children, className = "" }: { icon?: ReactNode; children: ReactNode; className?: string }) {
  return (
    <div className={`ios-row flex items-center gap-3 pl-4 ${className}`}>
      {icon}
      <div className="ios-row-body flex min-h-[48px] min-w-0 flex-1 items-center gap-3 py-2 pr-4">{children}</div>
    </div>
  );
}

export function Card({ children, className = "" }: { children: ReactNode; className?: string }) {
  return <div className={`rounded-[22px] bg-card ${className}`}>{children}</div>;
}

export function Tile({ label, value, sub, tone = "text-tint", valueClass = "" }: { label: string; value: string; sub?: string; tone?: string; valueClass?: string }) {
  return (
    <div className="flex min-w-0 flex-col gap-1 rounded-[18px] bg-card px-4 py-3.5">
      <p className={`text-[13px] font-semibold ${tone}`}>{label}</p>
      <p className={`truncate text-[26px] font-bold leading-tight tracking-[-0.02em] ${valueClass}`}>{value}</p>
      {sub && <p className="text-xs text-label2">{sub}</p>}
    </div>
  );
}

/** iOS segmented control. */
export function Segmented<T extends string>({
  options,
  value,
  onChange,
  label,
  className = "",
  small = false,
}: {
  options: { value: T; label: string }[];
  value: T;
  onChange: (v: T) => void;
  label: string;
  className?: string;
  small?: boolean;
}) {
  return (
    <div
      role="radiogroup"
      aria-label={label}
      className={`grid rounded-[9px] bg-fill p-[2px] ${className}`}
      style={{ gridTemplateColumns: `repeat(${options.length}, minmax(0, 1fr))` }}
    >
      {options.map((o) => {
        const on = o.value === value;
        return (
          <button
            key={o.value}
            type="button"
            role="radio"
            aria-checked={on}
            onClick={() => onChange(o.value)}
            className={`${small ? "h-7" : "h-8"} rounded-[7px] text-[13px] transition-all ${
              on ? "bg-segment font-semibold shadow-[0_3px_8px_rgba(0,0,0,0.12),0_0_0_0.5px_rgba(0,0,0,0.04)]" : "font-medium"
            }`}
          >
            {o.label}
          </button>
        );
      })}
    </div>
  );
}

export function ProgressBar({ pct, color, height = 4 }: { pct: number; color: string; height?: number }) {
  return (
    <div className="overflow-hidden rounded-full bg-track" style={{ height }}>
      <div
        className="h-full rounded-full transition-[width] duration-700"
        style={{ width: `${Math.max(0, Math.min(pct, 100))}%`, background: color }}
      />
    </div>
  );
}

/** Activity-style ring. */
export function Ring({ pct, color, size = 116, stroke = 16, label, sub }: { pct: number; color: string; size?: number; stroke?: number; label: string; sub: string }) {
  const r = (size - stroke) / 2;
  const c = 2 * Math.PI * r;
  const filled = (Math.max(0, Math.min(pct, 100)) / 100) * c;
  return (
    <div className="relative shrink-0" style={{ width: size, height: size }}>
      <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`} aria-hidden="true">
        <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke={color} strokeOpacity={0.15} strokeWidth={stroke} />
        <circle
          cx={size / 2}
          cy={size / 2}
          r={r}
          fill="none"
          stroke={color}
          strokeWidth={stroke}
          strokeLinecap="round"
          strokeDasharray={`${filled} ${c}`}
          transform={`rotate(-90 ${size / 2} ${size / 2})`}
          style={{ transition: "stroke-dasharray 0.8s cubic-bezier(0.16,1,0.3,1)" }}
        />
      </svg>
      <div className="absolute inset-0 flex flex-col items-center justify-center">
        <span className="text-[22px] font-bold leading-none">{label}</span>
        <span className="mt-1 text-[11px] font-medium text-label2">{sub}</span>
      </div>
    </div>
  );
}

export function Spinner({ className = "" }: { className?: string }) {
  return <span className={`inline-block h-5 w-5 animate-spin rounded-full border-2 border-current border-t-transparent ${className}`} />;
}

export function Banner({ tone, children }: { tone: "good" | "bad"; children: ReactNode }) {
  return (
    <div
      role={tone === "bad" ? "alert" : "status"}
      className={`animate-fade-up rounded-2xl px-4 py-3 text-[15px] ${tone === "good" ? "bg-good-soft text-good" : "bg-bad-soft text-bad"}`}
    >
      {children}
    </div>
  );
}
