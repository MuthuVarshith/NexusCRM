import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { API, Query, toParams } from './http';
import type * as m from './models';

@Injectable({ providedIn: 'root' })
export class InsightsApi {
  private readonly http = inject(HttpClient);

  dashboard = (query: Query) => this.http.get<m.Dashboard>(`${API}/dashboard`, { params: toParams(query) });
  report = (kind: m.ReportKind, query: Query) =>
    this.http.get<m.Report>(`${API}/reports/${kind}`, { params: toParams(query) });
  auditLogs = (query: Query) => this.http.get<m.Paged<m.AuditEntry>>(`${API}/audit-logs`, { params: toParams(query) });
}

@Injectable({ providedIn: 'root' })
export class WorkflowsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${API}/workflows`;

  list = () => this.http.get<m.Workflow[]>(this.url);
  triggers = () => this.http.get<m.WorkflowTrigger[]>(`${this.url}/triggers`);
  create = (body: m.SaveWorkflow) => this.http.post<{ id: string }>(this.url, body);
  update = (id: string, body: m.SaveWorkflow) => this.http.put<void>(`${this.url}/${id}`, body);
  setActive = (id: string, isActive: boolean) => this.http.put<void>(`${this.url}/${id}/active`, { isActive });
  remove = (id: string) => this.http.delete<void>(`${this.url}/${id}`);
  executions = (id: string, query: Query) =>
    this.http.get<m.Paged<m.WorkflowExecution>>(`${this.url}/${id}/executions`, { params: toParams(query) });
}
