import type {
  AnalysisResult, Dashboard, Expense, History, MonthlySummary, NewExpense, NewRecurring, Recurring,
} from "./types";

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const isJson = typeof init.body === "string";
  const res = await fetch(path, {
    ...init,
    headers: isJson ? { "Content-Type": "application/json", ...init.headers } : init.headers,
  });
  if (!res.ok) {
    const body = await res.json().catch(() => null);
    throw new Error(body?.error ?? `Request failed (${res.status})`);
  }
  return (res.status === 204 ? undefined : await res.json()) as T;
}

const json = (method: string, body: unknown): RequestInit => ({ method, body: JSON.stringify(body) });

export const api = {
  dashboard: () => request<Dashboard>("/api/dashboard"),
  history: () => request<History>("/api/history"),
  stats: (months = 6) => request<MonthlySummary[]>(`/api/stats?months=${months}`),

  createExpense: (input: NewExpense) => request<Expense>("/api/expenses", json("POST", input)),
  deleteExpense: (id: string) => request<void>(`/api/expenses/${id}`, { method: "DELETE" }),

  settings: () => request<{ weeklyBudget: number }>("/api/settings"),
  updateBudget: (weeklyBudget: number) => request<{ weeklyBudget: number }>("/api/settings", json("PUT", { weeklyBudget })),

  recurring: () => request<Recurring[]>("/api/recurring"),
  createRecurring: (input: NewRecurring) => request<Recurring>("/api/recurring", json("POST", input)),
  deleteRecurring: (id: string) => request<void>(`/api/recurring/${id}`, { method: "DELETE" }),

  analyze: (file: File) => {
    const form = new FormData();
    form.append("image", file);
    return request<AnalysisResult>("/api/analyze", { method: "POST", body: form });
  },
};
