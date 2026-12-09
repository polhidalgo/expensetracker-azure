export type Category = {
  label: string;
  icon: string;
  bg: string;
  text: string;
  border: string;
  color: string;
};

export const CATEGORIES: Category[] = [
  { label: "Groceries",     icon: "🛒", bg: "bg-emerald-500/10", text: "text-emerald-400", border: "border-emerald-800", color: "#22c55e" },
  { label: "Restaurant",    icon: "🍽️", bg: "bg-orange-500/10",  text: "text-orange-400",  border: "border-orange-800",  color: "#f97316" },
  { label: "Transport",     icon: "🚗", bg: "bg-blue-500/10",    text: "text-blue-400",    border: "border-blue-800",    color: "#3b82f6" },
  { label: "Coffee",        icon: "☕", bg: "bg-amber-500/10",   text: "text-amber-400",   border: "border-amber-800",   color: "#f59e0b" },
  { label: "Entertainment", icon: "🎬", bg: "bg-purple-500/10",  text: "text-purple-400",  border: "border-purple-800",  color: "#a855f7" },
  { label: "Health",        icon: "💊", bg: "bg-red-500/10",     text: "text-red-400",     border: "border-red-800",     color: "#ef4444" },
  { label: "Shopping",      icon: "🛍️", bg: "bg-pink-500/10",    text: "text-pink-400",    border: "border-pink-800",    color: "#ec4899" },
  { label: "Utilities",     icon: "⚡", bg: "bg-teal-500/10",    text: "text-teal-400",    border: "border-teal-800",    color: "#14b8a6" },
  { label: "Other",         icon: "📋", bg: "bg-zinc-500/10",    text: "text-zinc-400",    border: "border-zinc-700",    color: "#71717a" },
];

export function getCategoryMeta(label: string): Category {
  return (
    CATEGORIES.find((c) => c.label.toLowerCase() === label.toLowerCase()) ?? {
      label, icon: "📋", bg: "bg-zinc-500/10", text: "text-zinc-400", border: "border-zinc-700", color: "#71717a",
    }
  );
}

export const ENTRY_ICON: Record<string, string> = {
  photo: "📷",
  screenshot: "📱",
  manual: "✏️",
  wallet: "💳",
  bank: "🏦",
};
