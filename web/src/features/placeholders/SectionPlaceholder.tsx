interface SectionPlaceholderProps {
  title: string;
  description: string;
  phase: string;
}

export function SectionPlaceholder({ title, description, phase }: SectionPlaceholderProps) {
  return (
    <div className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-8 space-y-2">
      <span className="text-xs font-mono px-2 py-0.5 rounded bg-[var(--yuzu-tint)] text-[var(--yuzu-ink)]">
        {phase}
      </span>
      <h1 className="text-2xl font-bold tracking-tight pt-1">{title}</h1>
      <p className="text-sm text-[var(--ink-muted)] max-w-xl">{description}</p>
    </div>
  );
}
