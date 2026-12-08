import * as React from "react";
import { cn } from "@/lib/utils";

export const Input = React.forwardRef<
  HTMLInputElement,
  React.InputHTMLAttributes<HTMLInputElement>
>(({ className, type = "text", ...props }, ref) => (
  <input
    ref={ref}
    type={type}
    className={cn(
      "flex h-8.5 w-full rounded-[2px] border border-[#332437] bg-[#130F17] px-3 py-1.5 text-xs text-[#E9E1E8] placeholder:text-[#A88EAF]/45 transition-colors focus:border-[#A88EAF] focus:bg-[#17121B] focus:outline-none disabled:cursor-not-allowed disabled:opacity-45",
      className
    )}
    {...props}
  />
));
Input.displayName = "Input";

export const Textarea = React.forwardRef<
  HTMLTextAreaElement,
  React.TextareaHTMLAttributes<HTMLTextAreaElement>
>(({ className, ...props }, ref) => (
  <textarea
    ref={ref}
    className={cn(
      "flex min-h-[80px] w-full rounded-[2px] border border-[#332437] bg-[#130F17] px-3 py-2 text-xs text-[#E9E1E8] placeholder:text-[#A88EAF]/45 transition-colors focus:border-[#A88EAF] focus:bg-[#17121B] focus:outline-none disabled:cursor-not-allowed disabled:opacity-45",
      className
    )}
    {...props}
  />
));
Textarea.displayName = "Textarea";

export const Select = React.forwardRef<
  HTMLSelectElement,
  React.SelectHTMLAttributes<HTMLSelectElement>
>(({ className, children, ...props }, ref) => (
  <select
    ref={ref}
    className={cn(
      "flex h-8.5 w-full rounded-[2px] border border-[#332437] bg-[#130F17] px-3 py-1 text-xs text-[#E9E1E8] transition-colors focus:border-[#A88EAF] focus:bg-[#17121B] focus:outline-none disabled:cursor-not-allowed disabled:opacity-45 cursor-pointer",
      className
    )}
    {...props}
  >
    {children}
  </select>
));
Select.displayName = "Select";
