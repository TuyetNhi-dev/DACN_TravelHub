import type { ReactNode } from "react";
import { Icon, type IconName } from "@/components/ui/Icon";

/** One labelled cell of the home search box (input or select inside the label). */
export function SearchField({ icon, label, children }: { icon: IconName; label: string; children: ReactNode }) {
  return (
    <label className="search-field">
      <span className="field-icon"><Icon name={icon} /></span>
      <span><small>{label}</small>{children}</span>
    </label>
  );
}
