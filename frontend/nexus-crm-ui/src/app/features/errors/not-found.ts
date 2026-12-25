import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { EmptyState } from '../../shared/ui/bits';

@Component({
  imports: [EmptyState, RouterLink],
  template: `
    <app-empty title="There is no page at this address" text="The link may be old or mistyped.">
      <a class="btn" routerLink="/overview">Go to overview</a>
    </app-empty>
  `,
})
export class NotFound {}
