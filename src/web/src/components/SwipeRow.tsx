import { useRef, useState, type ReactNode } from "react";
import Icon from "./Icon";

const ACTION_WIDTH = 88;

/**
 * List row with iOS swipe-to-delete: drag left to reveal a red Delete button.
 * In edit mode a red minus button on the left reveals it too (keyboard and mouse friendly).
 */
export default function SwipeRow({
  children,
  onDelete,
  disabled = false,
  editing = false,
  label,
}: {
  children: ReactNode;
  onDelete: () => void;
  disabled?: boolean;
  editing?: boolean;
  label: string;
}) {
  const [offset, setOffset] = useState(0);
  const [dragging, setDragging] = useState(false);
  const start = useRef<{ x: number; y: number; base: number; locked: boolean | null } | null>(null);

  const dragged = useRef(false); // swallow the click that follows a swipe
  const open = offset <= -ACTION_WIDTH / 2;

  function onPointerDown(e: React.PointerEvent) {
    if (disabled || (e.pointerType === "mouse" && e.button !== 0)) return;
    start.current = { x: e.clientX, y: e.clientY, base: offset, locked: null };
  }

  function onPointerMove(e: React.PointerEvent) {
    const s = start.current;
    if (!s) return;
    const dx = e.clientX - s.x;
    const dy = e.clientY - s.y;
    if (s.locked === null) {
      if (Math.abs(dx) < 6 && Math.abs(dy) < 6) return;
      s.locked = Math.abs(dx) > Math.abs(dy); // horizontal swipe, otherwise let the page scroll
      if (s.locked) {
        dragged.current = true;
        (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
        setDragging(true);
      }
    }
    if (!s.locked) return;
    setOffset(Math.min(0, Math.max(-ACTION_WIDTH * 1.6, s.base + dx)));
  }

  function onPointerUp() {
    const s = start.current;
    start.current = null;
    if (!s?.locked) return;
    setDragging(false);
    if (offset < -ACTION_WIDTH * 1.4) {
      setOffset(0);
      onDelete();
    } else {
      setOffset(offset < -ACTION_WIDTH / 2 ? -ACTION_WIDTH : 0);
    }
  }

  return (
    <li className="ios-row relative overflow-hidden" style={{ touchAction: "pan-y" }}>
      <button
        type="button"
        onClick={() => { setOffset(0); onDelete(); }}
        disabled={disabled}
        tabIndex={open ? 0 : -1}
        aria-hidden={!open}
        className="absolute inset-y-0 right-0 flex items-center justify-center bg-[#FF3B30] text-[15px] font-semibold text-white"
        style={{ width: Math.max(ACTION_WIDTH, -offset) }}
      >
        Delete
      </button>
      <div
        className="relative flex items-center bg-card"
        style={{ transform: `translateX(${offset}px)`, transition: dragging ? "none" : "transform 0.3s cubic-bezier(0.16,1,0.3,1)" }}
        onPointerDown={onPointerDown}
        onPointerMove={onPointerMove}
        onPointerUp={onPointerUp}
        onPointerCancel={onPointerUp}
        onClickCapture={(e) => {
          if (dragged.current) { dragged.current = false; e.stopPropagation(); return; }
          if (open) { e.stopPropagation(); setOffset(0); }
        }}
      >
        {editing && (
          <button
            type="button"
            aria-label={`Delete ${label}`}
            onClick={(e) => { e.stopPropagation(); setOffset(open ? 0 : -ACTION_WIDTH); }}
            className="ml-3 flex h-11 w-8 shrink-0 items-center justify-center"
          >
            <span className="flex h-[22px] w-[22px] items-center justify-center rounded-full bg-[#FF3B30] text-white">
              <Icon name="minus" size={16} strokeWidth={2.6} />
            </span>
          </button>
        )}
        <div className="min-w-0 flex-1">{children}</div>
      </div>
    </li>
  );
}
