import { useId, useRef, useState, type KeyboardEvent, type ReactNode } from 'react';

export interface TabItem<Id extends string> {
  id: Id;
  label: string;
  content: ReactNode;
  /** Read again at each opening (a checklist, a log); the others keep what is being typed. */
  fresh?: boolean;
}

interface TabsProps<Id extends string> {
  /** Name of the list of tabs, for screen readers. */
  label: string;
  items: TabItem<Id>[];
  active: Id;
  onChange: (id: Id) => void;
}

/**
 * One screen cut into tabs (H94): only the open one is read, and one already opened keeps its
 * form as it was left. Keyboard: arrows, Home and End, as any list of tabs.
 */
export function Tabs<Id extends string>({ label, items, active, onChange }: TabsProps<Id>) {
  const base = useId();
  const list = useRef<HTMLDivElement>(null);
  const [visited, setVisited] = useState<Id[]>([active]);
  if (!visited.includes(active)) setVisited([...visited, active]);

  const move = (event: KeyboardEvent) => {
    const at = items.findIndex((item) => item.id === active);
    const to = { ArrowRight: at + 1, ArrowLeft: at - 1, Home: 0, End: items.length - 1 }[event.key];
    const index = to === undefined ? -1 : (to + items.length) % items.length;
    const next = items[index];
    if (!next) return;
    event.preventDefault();
    onChange(next.id);
    list.current?.querySelectorAll<HTMLButtonElement>('[role=tab]')[index]?.focus();
  };

  return (
    <>
      <div
        ref={list}
        role="tablist"
        aria-label={label}
        onKeyDown={move}
        className="mx-auto mt-4 flex w-full max-w-4xl flex-wrap gap-x-1 border-b border-rule-strong px-4"
      >
        {items.map((item) => {
          const open = item.id === active;
          return (
            <button
              key={item.id}
              type="button"
              role="tab"
              id={`${base}-tab-${item.id}`}
              aria-controls={`${base}-panel-${item.id}`}
              aria-selected={open}
              tabIndex={open ? 0 : -1}
              onClick={() => onChange(item.id)}
              className={`-mb-px min-h-12 border-b-4 px-3 font-semibold ${
                open ? 'border-indigo text-ink' : 'border-transparent text-ink-2'
              }`}
            >
              {item.label}
            </button>
          );
        })}
      </div>
      {items.map((item) => (
        <div
          key={item.id}
          role="tabpanel"
          id={`${base}-panel-${item.id}`}
          aria-labelledby={`${base}-tab-${item.id}`}
          hidden={item.id !== active}
          className="flex flex-col"
        >
          {(item.id === active || (visited.includes(item.id) && !item.fresh)) && item.content}
        </div>
      ))}
    </>
  );
}
