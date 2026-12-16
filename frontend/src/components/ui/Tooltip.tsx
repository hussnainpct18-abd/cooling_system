import { useId, type ReactNode } from 'react';

/**
 * Text that appears on hover AND keyboard focus (pure CSS, group-hover/group-focus-within), linked to the
 * trigger with aria-describedby so screen readers read it too.
 */
export function Tooltip({
  content,
  children,
}: {
  content: ReactNode;
  children: (describedBy: string) => ReactNode;
}) {
  const id = useId();
  return (
    <span className="group relative inline-flex">
      {children(id)}
      <span
        id={id}
        role="tooltip"
        className="glass-strong pointer-events-none invisible absolute right-0 top-full z-30 mt-2 w-72 rounded-control p-3 text-sm opacity-0 transition-opacity duration-150 group-focus-within:visible group-focus-within:opacity-100 group-hover:visible group-hover:opacity-100"
      >
        {content}
      </span>
    </span>
  );
}
