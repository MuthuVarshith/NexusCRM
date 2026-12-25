import { Injectable, signal } from '@angular/core';

export type ThemeChoice = 'light' | 'dark' | 'system';

const KEY = 'nexus-theme';

/** The initial theme is applied by `theme-init.js` before the app starts. */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly system = matchMedia('(prefers-color-scheme: dark)');
  private readonly saved = signal<ThemeChoice>((localStorage.getItem(KEY) as ThemeChoice | null) ?? 'system');
  readonly choice = this.saved.asReadonly();

  constructor() {
    this.system.addEventListener('change', () => this.apply());
  }

  choose(choice: ThemeChoice): void {
    this.saved.set(choice);
    if (choice === 'system') localStorage.removeItem(KEY);
    else localStorage.setItem(KEY, choice);
    this.apply();
  }

  private apply(): void {
    const choice = this.saved();
    const dark = choice === 'dark' || (choice === 'system' && this.system.matches);
    document.documentElement.dataset['theme'] = dark ? 'dark' : 'light';
  }
}
