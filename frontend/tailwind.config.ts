import type { Config } from 'tailwindcss';

// Tailwind reads the design tokens from CSS variables (src/styles/tokens.css), so a colour is defined
// ONCE and both Tailwind classes (bg-glass, text-accent ...) and plain CSS use the same value.
export default {
  content: ['./index.html', './src/**/*.{ts,tsx}'],
  theme: {
    extend: {
      colors: {
        bg: 'var(--bg)',
        glass: 'var(--glass)',
        'glass-strong': 'var(--glass-strong)',
        'glass-border': 'var(--glass-border)',
        text: 'var(--text)',
        muted: 'var(--text-muted)',
        accent: 'var(--accent)',
        'on-accent': 'var(--on-accent)',
        selected: 'var(--selected)',
        'on-selected': 'var(--on-selected)',
        critical: 'var(--critical)',
        warning: 'var(--warning)',
        ok: 'var(--ok)',
        stale: 'var(--stale)',
      },
      fontFamily: {
        sans: ['"Inter Tight"', 'system-ui', 'sans-serif'],
      },
      borderRadius: {
        panel: 'var(--radius-panel)',
        control: 'var(--radius-control)',
      },
      boxShadow: {
        glass: 'var(--shadow-glass)',
      },
    },
  },
  plugins: [],
} satisfies Config;
