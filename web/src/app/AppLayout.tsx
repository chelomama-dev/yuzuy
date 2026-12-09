import {
  Activity,
  AlertTriangle,
  LogOut,
  Menu,
  Moon,
  Settings,
  ShieldCheck,
  Sun,
  Users,
  X,
} from 'lucide-react';
import { NavLink, Outlet } from 'react-router-dom';
import { useEffect, useState } from 'react';
import { useAuth } from '../core/auth/AuthContext';
import type { TeamMembership } from '../core/api/types';

interface AppLayoutProps {
  teams: TeamMembership[];
  selectedTeamId: string;
  onSelectTeam: (teamId: string) => void;
  openIncidentsCount: number;
}

type Theme = 'dark' | 'light';

const THEME_STORAGE_KEY = 'yuzuy.theme';

function readStoredTheme(): Theme | null {
  try {
    const stored = window.localStorage.getItem(THEME_STORAGE_KEY);
    return stored === 'dark' || stored === 'light' ? stored : null;
  } catch {
    return null;
  }
}

function systemTheme(): Theme {
  return window.matchMedia?.('(prefers-color-scheme: light)').matches ? 'light' : 'dark';
}

const navItems = [
  { to: '/', label: 'Panel', icon: Activity, end: true },
  { to: '/monitors', label: 'Monitores', icon: ShieldCheck, end: false },
  { to: '/incidents', label: 'Incidentes', icon: AlertTriangle, end: false },
  { to: '/teams', label: 'Equipos', icon: Users, end: false },
  { to: '/settings', label: 'Ajustes', icon: Settings, end: false },
];

export function AppLayout({
  teams,
  selectedTeamId,
  onSelectTeam,
  openIncidentsCount,
}: AppLayoutProps) {
  const { userEmail, isDemoMode, signOut } = useAuth();
  // Follows the system until the user picks a theme; the pick is then remembered.
  const [storedTheme, setStoredTheme] = useState<Theme | null>(readStoredTheme);
  const theme = storedTheme ?? systemTheme();
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);

  useEffect(() => {
    if (storedTheme) {
      document.documentElement.setAttribute('data-theme', storedTheme);
    } else {
      document.documentElement.removeAttribute('data-theme');
    }
  }, [storedTheme]);

  const toggleTheme = () => {
    const next: Theme = theme === 'dark' ? 'light' : 'dark';
    setStoredTheme(next);
    try {
      window.localStorage.setItem(THEME_STORAGE_KEY, next);
    } catch {
      // Storage can be blocked (private mode); the choice still applies for this session.
    }
  };

  return (
    <div className="min-h-screen flex flex-col md:flex-row bg-[var(--bg)] text-[var(--ink)]">
      <div className="md:hidden flex items-center justify-between px-4 py-3 border-b border-[var(--border)] bg-[var(--surface)]">
        <div className="flex items-center gap-2">
          <img src="/icon-512.png" alt="" width={24} height={24} className="h-6 w-6 rounded-md" />
          <span className="font-bold tracking-tight">Yuzuy</span>
          {isDemoMode && (
            <span className="text-[10px] font-mono px-1.5 py-0.5 rounded bg-[var(--yuzu-tint)] text-[var(--yuzu-ink)]">
              DEMO
            </span>
          )}
        </div>
        <button
          type="button"
          onClick={() => setMobileMenuOpen((prev) => !prev)}
          aria-label="Abrir menú"
          className="p-2 rounded-lg border border-[var(--border)] text-[var(--ink)] cursor-pointer"
        >
          {mobileMenuOpen ? <X className="h-4 w-4" /> : <Menu className="h-4 w-4" />}
        </button>
      </div>

      <aside
        className={`${
          mobileMenuOpen ? 'flex' : 'hidden'
        } md:flex w-full md:w-64 shrink-0 border-b md:border-b-0 md:border-r border-[var(--border)] bg-[var(--surface)] flex-col`}
      >
        <div className="hidden md:flex px-5 py-5 border-b border-[var(--border)] items-center justify-between">
          <div className="flex items-center gap-2.5">
            <img src="/icon-512.png" alt="" width={28} height={28} className="h-7 w-7 rounded-[7px]" />
            <span className="font-bold tracking-tight text-lg">Yuzuy</span>
          </div>
          {isDemoMode && (
            <span className="text-[11px] font-mono px-2 py-0.5 rounded bg-[var(--yuzu-tint)] text-[var(--yuzu-ink)]">
              DEMO
            </span>
          )}
        </div>

        <div className="p-4 border-b border-[var(--border)]">
          <label
            htmlFor={teams.length === 0 ? undefined : 'team-select'}
            className="block text-xs uppercase tracking-wider text-[var(--ink-subtle)] mb-1.5"
          >
            Equipo activo
          </label>
          {teams.length === 0 ? (
            <p className="text-sm text-[var(--ink-muted)]">Aún no tienes equipo</p>
          ) : (
            <select
              id="team-select"
              value={selectedTeamId}
              onChange={(e) => onSelectTeam(e.target.value)}
              className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
            >
              {teams.map((team) => (
                <option key={team.teamId} value={team.teamId}>
                  {team.name}
                </option>
              ))}
            </select>
          )}
        </div>

        <nav className="flex-1 p-3 space-y-1" aria-label="Navegación principal">
          {navItems.map(({ to, label, icon: Icon, end }) => (
            <NavLink
              key={to}
              to={to}
              end={end}
              onClick={() => setMobileMenuOpen(false)}
              className={({ isActive }) =>
                `flex items-center justify-between px-3 py-2.5 rounded-lg text-sm font-medium transition-colors ${
                  isActive
                    ? 'bg-[var(--yuzu-tint)] text-[var(--yuzu-ink)]'
                    : 'text-[var(--ink-muted)] hover:bg-[var(--surface-raised)] hover:text-[var(--ink)]'
                }`
              }
            >
              <span className="flex items-center gap-2.5">
                <Icon className="h-4 w-4" />
                {label}
              </span>
              {to === '/incidents' && openIncidentsCount > 0 && (
                <span className="text-xs font-mono px-1.5 py-0.5 rounded-full bg-[var(--down-bg)] text-[var(--down-ink)]">
                  {openIncidentsCount}
                </span>
              )}
            </NavLink>
          ))}
        </nav>

        <div className="p-4 border-t border-[var(--border)] space-y-3">
          <div className="text-xs text-[var(--ink-subtle)] truncate" title={userEmail ?? ''}>
            {userEmail}
          </div>
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={toggleTheme}
              className="flex-1 inline-flex items-center justify-center gap-1.5 px-3 py-1.5 rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] text-xs text-[var(--ink-muted)] hover:text-[var(--ink)] cursor-pointer"
            >
              {theme === 'dark' ? <Sun className="h-3.5 w-3.5" /> : <Moon className="h-3.5 w-3.5" />}
              {theme === 'dark' ? 'Claro' : 'Oscuro'}
            </button>
            <button
              type="button"
              onClick={() => void signOut()}
              className="inline-flex items-center justify-center gap-1.5 px-3 py-1.5 rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] text-xs text-[var(--ink-muted)] hover:text-[var(--down-ink)] cursor-pointer"
              aria-label="Cerrar sesión"
            >
              <LogOut className="h-3.5 w-3.5" />
            </button>
          </div>
        </div>
      </aside>

      <main className="flex-1 min-w-0 p-4 sm:p-6 md:p-8 overflow-y-auto">
        <div className="max-w-6xl mx-auto">
          <Outlet />
        </div>
      </main>
    </div>
  );
}
