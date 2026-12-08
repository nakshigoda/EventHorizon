import * as React from "react";
import { X } from "lucide-react";
import { cn } from "@/lib/utils";

interface DrawerProps {
  open: boolean;
  onClose: () => void;
  title: string;
  subtitle?: string;
  eyebrow?: string;
  widthClass?: string;
  children: React.ReactNode;
  footer?: React.ReactNode;
}

export function Drawer({
  open,
  onClose,
  title,
  subtitle,
  eyebrow,
  widthClass = "max-w-xl",
  children,
  footer,
}: DrawerProps) {
  React.useEffect(() => {
    if (!open) return;
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [open, onClose]);

  if (!open) return null;

  return (
    <div
      className="fixed inset-0 z-50 flex justify-end bg-[#0E0B11]/80 backdrop-blur-[2px]"
      onClick={onClose}
      role="dialog"
      aria-modal="true"
      aria-label={title}
    >
      <div
        className={cn(
          "eh-drawer-enter relative flex h-full w-full flex-col border-l border-[#39283D] bg-[#1B1521] text-[#E9E1E8] shadow-2xl",
          widthClass
        )}
        onClick={(event) => event.stopPropagation()}
      >
        <div className="flex items-start justify-between gap-4 border-b border-[#39283D] bg-[#141018] px-7 py-5">
          <div className="min-w-0">
            {eyebrow && (
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF] mb-1">
                {eyebrow}
              </div>
            )}
            <h3 className="font-serif text-[26px] tracking-[-0.015em] text-[#E9E1E8] leading-tight truncate">
              {title}
            </h3>
            {subtitle && (
              <p className="mt-1 font-mono text-[11px] text-[#A88EAF] truncate">{subtitle}</p>
            )}
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close panel"
            className="flex h-7 w-7 shrink-0 items-center justify-center rounded-[2px] border border-[#39283D] bg-[#1B1521] text-[#A88EAF] transition-colors hover:border-[#A88EAF]/60 hover:text-[#E9E1E8] cursor-pointer"
          >
            <X className="h-3.5 w-3.5" />
          </button>
        </div>

        <div className="flex-1 overflow-y-auto px-7 py-6">{children}</div>

        {footer && (
          <div className="border-t border-[#39283D] bg-[#141018] px-7 py-4">{footer}</div>
        )}
      </div>
    </div>
  );
}
