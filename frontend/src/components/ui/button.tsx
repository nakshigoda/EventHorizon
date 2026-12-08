import * as React from "react";
import { Slot } from "@radix-ui/react-slot";
import { cva, type VariantProps } from "class-variance-authority";
import { cn } from "@/lib/utils";

const buttonVariants = cva(
  "inline-flex items-center justify-center gap-2 whitespace-nowrap rounded-[2px] text-[12px] font-medium tracking-[0.02em] transition-all duration-150 focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-[#D8C8DC]/60 disabled:pointer-events-none disabled:opacity-40 cursor-pointer",
  {
    variants: {
      variant: {
        default:
          "bg-[#D8C8DC] text-[#17121B] hover:bg-[#E9E1E8] active:translate-y-[0.5px]",
        secondary:
          "bg-[#1C1621] text-[#E9E1E8] border border-[#39283D] hover:border-[#A88EAF]/60 hover:bg-[#241B29]",
        ghost:
          "text-[#A88EAF] hover:text-[#E9E1E8] hover:bg-[#241B29]/70",
        amber:
          "bg-[#D6A66F]/10 text-[#D6A66F] border border-[#D6A66F]/40 hover:bg-[#D6A66F]/18 hover:border-[#D6A66F]/70",
        destructive:
          "bg-[#C47C82]/10 text-[#C47C82] border border-[#C47C82]/45 hover:bg-[#C47C82]/18 hover:border-[#C47C82]/75",
      },
      size: {
        default: "h-8 px-4 py-1.5",
        sm: "h-7 px-3 text-[11px]",
        xs: "h-6 px-2.5 text-[11px]",
        icon: "h-8 w-8",
      },
    },
    defaultVariants: {
      variant: "default",
      size: "default",
    },
  }
);

export interface ButtonProps
  extends React.ButtonHTMLAttributes<HTMLButtonElement>,
    VariantProps<typeof buttonVariants> {
  asChild?: boolean;
}

const Button = React.forwardRef<HTMLButtonElement, ButtonProps>(
  ({ className, variant, size, asChild = false, ...props }, ref) => {
    const Comp = asChild ? Slot : "button";
    return (
      <Comp
        className={cn(buttonVariants({ variant, size, className }))}
        ref={ref}
        {...props}
      />
    );
  }
);
Button.displayName = "Button";

export { Button, buttonVariants };
