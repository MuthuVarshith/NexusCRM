import { Component, DestroyRef, ElementRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatAutocompleteModule, MatAutocompleteSelectedEvent } from '@angular/material/autocomplete';
import { Router } from '@angular/router';
import { catchError, debounceTime, distinctUntilChanged, map, of, switchMap } from 'rxjs';
import { recordLink } from '../../shared/pipes/labels';
import { Icon } from '../../shared/ui/icon';
import { SearchApi } from '../api/engagement.api';
import type { SearchHit } from '../api/models';

const ICONS: Record<SearchHit['type'], string> = {
  Lead: 'target',
  Contact: 'contact',
  Company: 'building-2',
  Deal: 'handshake',
  Task: 'square-check',
};

@Component({
  selector: 'app-global-search',
  imports: [ReactiveFormsModule, MatAutocompleteModule, Icon],
  template: `
    <app-icon name="search" [size]="16" />
    <input
      #box
      type="search"
      placeholder="Search people, companies and deals"
      aria-label="Search everything"
      [formControl]="text"
      [matAutocomplete]="results"
    />
    <kbd aria-hidden="true">/</kbd>
    <mat-autocomplete #results="matAutocomplete" [displayWith]="blank" (optionSelected)="open($event)">
      @for (hit of hits(); track hit.id) {
        <mat-option [value]="hit">
          <span class="hit"
            ><app-icon [name]="icons[hit.type]" [size]="16" /><span
              >{{ hit.name }}
              @if (hit.detail) {
                <small>{{ hit.detail }}</small>
              }
            </span></span
          >
        </mat-option>
      }
      @if (nothing()) {
        <mat-option disabled>Nothing matches “{{ nothing() }}”</mat-option>
      }
    </mat-autocomplete>
  `,
  styles: `
    :host {
      position: relative;
      display: block;
      width: min(420px, 100%);
    }
    :host > app-icon {
      position: absolute;
      top: 10px;
      left: 12px;
      color: var(--ink-3);
    }
    input {
      width: 100%;
      height: 36px;
      padding: 0 34px 0 36px;
      border: 1px solid transparent;
      border-radius: 9px;
      background: color-mix(in srgb, var(--sheet) 65%, transparent);
      font-size: 0.875rem;
    }
    input::placeholder {
      color: var(--ink-2);
    }
    input:focus {
      background: var(--sheet);
    }
    kbd {
      position: absolute;
      top: 8px;
      right: 9px;
      padding: 0 6px;
      border: 1px solid var(--line-strong);
      border-radius: 5px;
      color: var(--ink-3);
      font: inherit;
      font-size: 0.75rem;
    }
    input:focus ~ kbd {
      display: none;
    }
    .hit {
      display: flex;
      align-items: center;
      gap: 10px;
      font-size: 0.875rem;
      line-height: 1.3;
    }
    small {
      display: block;
      color: var(--ink-3);
    }
  `,
  host: { '(document:keydown)': 'shortcut($event)', role: 'search' },
})
export class GlobalSearch {
  private readonly router = inject(Router);
  private readonly box = viewChild.required<ElementRef<HTMLInputElement>>('box');
  protected readonly icons = ICONS;
  protected readonly text = new FormControl<string | SearchHit>('', { nonNullable: true });
  protected readonly hits = signal<SearchHit[]>([]);
  protected readonly nothing = signal<string | null>(null);

  constructor() {
    const api = inject(SearchApi);
    this.text.valueChanges
      .pipe(
        map((value) => (typeof value === 'string' ? value.trim() : '')),
        debounceTime(220),
        distinctUntilChanged(),
        switchMap((q) =>
          q.length < 2
            ? of({ q: '', hits: [] as SearchHit[] })
            : api.search(q).pipe(
                map((hits) => ({ q, hits })),
                catchError(() => of({ q: '', hits: [] as SearchHit[] })),
              ),
        ),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe(({ q, hits }) => {
        this.hits.set(hits);
        this.nothing.set(q && hits.length === 0 ? q : null);
      });
  }

  protected readonly blank = () => '';

  protected open(event: MatAutocompleteSelectedEvent): void {
    const hit = event.option.value as SearchHit;
    this.text.setValue('');
    this.box().nativeElement.blur();
    void this.router.navigate(recordLink(hit.type, hit.id));
  }

  protected shortcut(event: KeyboardEvent): void {
    const target = event.target as HTMLElement;
    if (event.key !== '/' || event.ctrlKey || event.metaKey || /^(INPUT|TEXTAREA|SELECT)$/.test(target.tagName)) return;
    if (document.querySelector('.mat-mdc-dialog-container')) return;
    event.preventDefault();
    this.box().nativeElement.focus();
  }
}
