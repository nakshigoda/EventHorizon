import * as React from "react";
import { cva, type VariantProps } from "class-variance-authority";
import { cn } from "@/lib/utils";

const badgeVariants = cva(
  "inline-flex items-center gap-1.5 font-mono text-[10px] font-medium tracking-[0.08em] uppercase whitespace-nowrap",
  {
    variants: {
      variant: {
        neutral: "rounded-[2px] border border-[#39283D] bg-[#17121B] px-2 py-0.5 text-[#E9E1E8]",
        lavender: "rounded-[2px] border border-[#A88EAF]/30 bg-[#241B29] px-2 py-0.5 text-[#D8C8DC]",
        muted: "rounded-[2px] border border-[#332437] bg-transparent px-2 py-0.5 text-[#A88EAF]",
        amber: "rounded-[2px] border border-[#D6A66F]/35 bg-[#D6A66F]/8 px-2 py-0.5 text-[#D6A66F]",
        rose: "rounded-[2px] border border-[#C47C82]/40 bg-[#C47C82]/10 px-2 py-0.5 text-[#C47C82]",
      },
      appearance: {
        tag: "",
        inline: "border-0 bg-transparent px-0 py-0",
      },
    },
    defaultVariants: {
      variant: "neutral",
      appearance: "tag",
    },
  }
);

const DOT_COLORS: Record<NonNullable<VariantProps<typeof badgeVariants>["variant"]>, string> = {
  neutral: "bg-[#D8C8DC]",
  lavender: "bg-[#A88EAF]",
  muted: "bg-[#A88EAF]/55",
  amber: "bg-[#D6A66F]",
  rose: "bg-[#C47C82]",
};

export interface BadgeProps
  extends React.HTMLAttributes<HTMLSpanElement>,
    VariantProps<typeof badgeVariants> {
  dot?: boolean;
}

function Badge({
  className,
  variant = "neutral",
  appearance = "tag",
  dot = false,
  children,
  ...props
}: BadgeProps) {
  const tone = variant ?? "neutral";
  return (
    <span className={cn(badgeVariants({ variant: tone, appearance }), className)} {...props}>
      {dot && <span className={cn("h-1.5 w-1.5 shrink-0 rotate-45", DOT_COLORS[tone])} />}
      {children}
    </span>
  );
}

export { Badge, badgeVariants };
