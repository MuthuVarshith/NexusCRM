import { inject, Injectable, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';

/** Names the page for the browser tab and the breadcrumbs. Detail screens call `set` once they know the record. */
@Injectable({ providedIn: 'root' })
export class PageTitle extends TitleStrategy {
  private readonly title = inject(Title);
  private readonly current = signal('');
  readonly name = this.current.asReadonly();

  override updateTitle(snapshot: RouterStateSnapshot): void {
    this.set(this.buildTitle(snapshot) ?? '');
  }

  set(name: string): void {
    this.current.set(name);
    this.title.setTitle(name ? `${name} | NexusCRM` : 'NexusCRM');
  }
}
