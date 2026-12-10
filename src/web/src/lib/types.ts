export type EntryType = "manual" | "photo" | "screenshot" | "wallet" | "bank";
export type Frequency = "biweekly" | "monthly" | "weekly";

export type Expense = {
  id: string;
  category: string;
  price: number;
  date: string; // yyyy-MM-dd
  description: string | null;
  entryType: EntryType;
  weekStart: string;
  createdAt: string;
};

export type Dashboard = {
  weekStart: string;
  today: string; // Brisbane date
  weeklyBudget: number;
  amortizedWeekly: number;
  expenses: Expense[];
};

export type WeekSummary = { weekStart: string; total: number; count: number };

export type History = {
  weeklyBudget: number;
  amortizedWeekly: number;
  weeks: WeekSummary[];
};

export type MonthlySummary = {
  month: string; // "Dec 2026"
  monthKey: string; // "2026-12"
  variableTotal: number;
  fixedTotal: number;
  totalSpent: number;
  monthlyBudget: number;
  savings: number;
  byCategory: { category: string; total: number }[];
};

export type Recurring = {
  id: string;
  name: string;
  amount: number;
  frequency: Frequency;
  category: string;
  createdAt: string;
  matchText: string | null;
};

export type AnalysisResult = { category: string; price: number; date: string };

export type NewExpense = {
  category: string;
  price: number;
  date: string;
  description?: string;
  entryType: "manual" | "photo" | "screenshot";
};

export type NewRecurring = { name: string; amount: number; frequency: Frequency; category: string; matchText?: string };
