import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { EmptyState } from '../../shared/ui/bits';

@Component({
  imports: [EmptyState, RouterLink],
  template: `
    <app-empty
      icon="circle-alert"
      title="Your role does not include this page"
      text="An owner or administrator of your organization can change what your role may do."
    >
      <a class="btn" routerLink="/overview">Go to overview</a>
    </app-empty>
  `,
})
export class NoAccess {}
