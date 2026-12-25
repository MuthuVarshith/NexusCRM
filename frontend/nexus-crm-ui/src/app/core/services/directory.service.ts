import { inject, Injectable } from '@angular/core';
import { catchError, Observable, of, shareReplay } from 'rxjs';
import { PipelinesApi } from '../api/deals.api';
import type { MemberOption, Pipeline } from '../api/models';
import { OrganizationApi } from '../api/organization.api';

/** Small lists that many forms and filters need. Loaded once; call `reset` after changing them. */
@Injectable({ providedIn: 'root' })
export class DirectoryService {
  private readonly organization = inject(OrganizationApi);
  private readonly pipelineApi = inject(PipelinesApi);
  private members$?: Observable<MemberOption[]>;
  private pipelines$?: Observable<Pipeline[]>;

  members(): Observable<MemberOption[]> {
    return (this.members$ ??= this.organization.memberOptions().pipe(
      catchError(() => this.forget('members', [] as MemberOption[])),
      shareReplay(1),
    ));
  }

  pipelines(): Observable<Pipeline[]> {
    return (this.pipelines$ ??= this.pipelineApi.list().pipe(
      catchError(() => this.forget('pipelines', [] as Pipeline[])),
      shareReplay(1),
    ));
  }

  reset(): void {
    this.members$ = undefined;
    this.pipelines$ = undefined;
  }

  private forget<T>(list: 'members' | 'pipelines', fallback: T): Observable<T> {
    if (list === 'members') this.members$ = undefined;
    else this.pipelines$ = undefined;
    return of(fallback);
  }
}
