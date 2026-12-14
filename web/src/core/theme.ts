import { useSyncExternalStore } from 'react';

/** What the user picked; `system` (nothing stored) follows the OS (ADR 0010). */
export type ThemePreference = 'system' | 'light' | 'dark';

/** Same key as the mobile app. */
export const THEME_STORAGE_KEY = 'yuzuy.theme';

const listeners = new Set<() => void>();

function readStored(): ThemePreference {
  try {
    const stored = window.localStorage.getItem(THEME_STORAGE_KEY);
    return stored === 'dark' || stored === 'light' ? stored : 'system';
  } catch {
    return 'system';
  }
}

let preference: ThemePreference = readStored();

/** Puts the stored preference on <html>; the CSS follows the OS when there is none. */
export function applyThemePreference() {
  if (preference === 'system') {
    document.documentElement.removeAttribute('data-theme');
  } else {
    document.documentElement.setAttribute('data-theme', preference);
  }
}

applyThemePreference();

export function systemTheme(): 'light' | 'dark' {
  return window.matchMedia?.('(prefers-color-scheme: light)').matches ? 'light' : 'dark';
}

export function setThemePreference(next: ThemePreference) {
  preference = next;
  try {
    if (next === 'system') {
      window.localStorage.removeItem(THEME_STORAGE_KEY);
    } else {
      window.localStorage.setItem(THEME_STORAGE_KEY, next);
    }
  } catch {
    // Storage can be blocked (private mode); the choice still applies for this session.
  }
  applyThemePreference();
  listeners.forEach((listener) => listener());
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

/** The stored preference, shared by every component that shows or changes it. */
export function useThemePreference(): ThemePreference {
  return useSyncExternalStore(subscribe, () => preference);
}

/** Re-reads storage; for tests that change it between renders. */
export function reloadThemePreference() {
  preference = readStored();
  applyThemePreference();
  listeners.forEach((listener) => listener());
}
