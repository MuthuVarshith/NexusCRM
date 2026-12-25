import { Directive, effect, inject, input, TemplateRef, ViewContainerRef } from '@angular/core';
import type { Permission } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';

/** Shows an element only to people who may use it: `*appCan="'CreateLead'"`. */
@Directive({ selector: '[appCan]' })
export class Can {
  readonly appCan = input.required<Permission | Permission[]>();

  constructor() {
    const session = inject(SessionStore);
    const template = inject<TemplateRef<unknown>>(TemplateRef);
    const container = inject(ViewContainerRef);
    effect(() => {
      const needed = this.appCan();
      const allowed = session.can(...(Array.isArray(needed) ? needed : [needed]));
      if (allowed && container.length === 0) container.createEmbeddedView(template);
      if (!allowed) container.clear();
    });
  }
}
