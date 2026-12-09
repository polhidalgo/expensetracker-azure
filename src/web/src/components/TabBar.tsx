import { Link, useLocation } from "react-router";
import Icon, { type IconName } from "./Icon";

const TABS: { href: string; label: string; icon: IconName }[] = [
  { href: "/", label: "Summary", icon: "home" },
  { href: "/history", label: "History", icon: "clock" },
  { href: "/stats", label: "Stats", icon: "chart" },
  { href: "/settings", label: "Settings", icon: "sliders" },
];

/** Floating, translucent tab bar with a separate add button (iOS 26 style). */
export default function TabBar() {
  const path = useLocation().pathname;
  if (path === "/add") return null;

  return (
    <nav
      aria-label="Tabs"
      className="fixed inset-x-0 bottom-0 z-50 px-4 pb-[max(env(safe-area-inset-bottom),16px)] pointer-events-none"
    >
      <div className="mx-auto flex max-w-xl items-center gap-2.5 pointer-events-auto">
        <div className="flex h-[62px] flex-1 items-center rounded-full bg-bar p-1 shadow-[0_8px_30px_rgba(0,0,0,0.12),inset_0_0_0_0.5px_rgba(128,128,128,0.25)] backdrop-blur-xl backdrop-saturate-150">
          {TABS.map((t) => {
            const on = path === t.href;
            return (
              <Link
                key={t.href}
                to={t.href}
                aria-current={on ? "page" : undefined}
                className={`flex h-[54px] min-w-0 flex-1 flex-col items-center justify-center gap-0.5 rounded-full transition-colors ${
                  on ? "bg-tint-soft text-tint" : "text-label3"
                }`}
              >
                <Icon name={t.icon} size={24} strokeWidth={on ? 2 : 1.8} />
                <span className={`text-[10px] ${on ? "font-semibold" : "font-medium"}`}>{t.label}</span>
              </Link>
            );
          })}
        </div>
        <Link
          to="/add"
          aria-label="Add expense"
          className="pressable flex h-[62px] w-[62px] shrink-0 items-center justify-center rounded-full bg-tint text-white shadow-[0_8px_24px_rgba(0,122,255,0.35)]"
        >
          <Icon name="plus" size={26} strokeWidth={2.4} />
        </Link>
      </div>
    </nav>
  );
}
