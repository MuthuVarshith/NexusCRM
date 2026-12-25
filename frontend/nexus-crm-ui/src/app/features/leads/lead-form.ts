import { Component, effect, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { of } from 'rxjs';
import { LeadsApi } from '../../core/api/leads.api';
import type { DuplicateMatch, Lead, LeadSource } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';
import { ToastService } from '../../core/services/toast.service';
import { orNull, phoneValidator, warnOnLeave } from '../../shared/forms/errors';
import { MemberField, SelectField, TextField } from '../../shared/forms/fields';
import { createSaver } from '../../shared/forms/save';
import { DuplicateNotice } from '../../shared/records/duplicate-notice';
import { PageHeader } from '../../shared/ui/bits';
import { enumOptions } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { LEAD_SOURCES } from './lead-choices';

@Component({
  imports: [ReactiveFormsModule, RouterLink, DuplicateNotice, Icon, MemberField, PageHeader, ResourceView, SelectField, TextField],
  templateUrl: './lead-form.html',
  styles: `
    form {
      max-width: 760px;
    }
    fieldset {
      margin: 0 0 18px;
      padding: 0;
      border: 0;
    }
    legend {
      margin-bottom: 12px;
      padding: 0;
      font-weight: 600;
    }
    footer {
      display: flex;
      gap: 8px;
    }
  `,
})
export class LeadForm {
  readonly id = input<string>();
  private readonly api = inject(LeadsApi);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly builder = inject(NonNullableFormBuilder);
  protected readonly session = inject(SessionStore);
  protected readonly sources = enumOptions(LEAD_SOURCES);
  protected readonly duplicates = signal<DuplicateMatch[] | null>(null);

  protected readonly form = this.builder.group({
    firstName: ['', [Validators.required, Validators.maxLength(100)]],
    lastName: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.email, Validators.maxLength(256)]],
    phone: ['', phoneValidator],
    companyName: ['', Validators.maxLength(200)],
    jobTitle: ['', Validators.maxLength(150)],
    source: this.builder.control<LeadSource>('Website'),
    industry: ['', Validators.maxLength(100)],
    location: ['', Validators.maxLength(200)],
    score: [50, [Validators.required, Validators.min(0), Validators.max(100)]],
    description: ['', Validators.maxLength(4000)],
    ownerId: this.builder.control<string | null>(null),
  });
  protected readonly saver = createSaver(this.form);
  /** The lead being edited, or an empty placeholder for a new one. */
  protected readonly lead = rxResource({
    params: () => ({ id: this.id() }),
    stream: ({ params }) => (params.id ? this.api.get(params.id) : of({} as Partial<Lead>)),
  });

  constructor() {
    warnOnLeave(() => this.form.dirty);
    effect(() => {
      if (!this.lead.hasValue()) return;
      const lead = this.lead.value();
      this.form.patchValue(Object.fromEntries(Object.entries(lead).map(([key, value]) => [key, value ?? ''])));
    });
  }

  protected async save(allowDuplicate = false): Promise<void> {
    const value = this.form.getRawValue();
    const body = {
      ...value,
      email: orNull(value.email),
      phone: orNull(value.phone),
      companyName: orNull(value.companyName),
      jobTitle: orNull(value.jobTitle),
      industry: orNull(value.industry),
      location: orNull(value.location),
      description: orNull(value.description),
    };
    const id = this.id();
    this.duplicates.set(null);
    const saved = await this.saver.run(
      id ? this.api.update(id, { ...body, version: (this.lead.value() as Lead).version }) : this.api.create({ ...body, allowDuplicate }),
      (problem) => {
        if (problem.code !== 'duplicate' || !Array.isArray(problem.details)) return false;
        this.duplicates.set(problem.details as DuplicateMatch[]);
        return true;
      },
    );
    if (!saved) return;
    this.form.markAsPristine();
    this.toast.done(id ? 'Lead saved.' : 'Lead created.');
    await this.router.navigate(['/leads', saved.value.id]);
  }
}
