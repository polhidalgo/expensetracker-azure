import type { IconName } from "../components/Icon";

export type Category = {
  label: string;
  icon: IconName;
  color: string; // iOS system color, used for the icon tile and charts
};

export const CATEGORIES: Category[] = [
  { label: "Groceries",     icon: "cart",   color: "#34C759" },
  { label: "Restaurant",    icon: "fork",   color: "#FF9500" },
  { label: "Transport",     icon: "car",    color: "#007AFF" },
  { label: "Coffee",        icon: "cup",    color: "#A2845E" },
  { label: "Entertainment", icon: "film",   color: "#AF52DE" },
  { label: "Health",        icon: "heart",  color: "#FF3B30" },
  { label: "Shopping",      icon: "bag",    color: "#FF2D55" },
  { label: "Utilities",     icon: "bolt",   color: "#30B0C7" },
  { label: "Other",         icon: "dots",   color: "#8E8E93" },
];

export function getCategoryMeta(label: string): Category {
  return (
    CATEGORIES.find((c) => c.label.toLowerCase() === label.toLowerCase()) ?? {
      label, icon: "dots", color: "#8E8E93",
    }
  );
}

export const ENTRY_LABEL: Record<string, string> = {
  photo: "Photo",
  screenshot: "Screenshot",
  manual: "Manual",
  wallet: "Wallet",
  bank: "Bank",
};

export const money = (n: number, digits = 2) =>
  `${n < 0 ? "-" : ""}$${Math.abs(n).toLocaleString("en-AU", { minimumFractionDigits: digits, maximumFractionDigits: digits })}`;
