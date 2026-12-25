import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { API, Query, toParams } from './http';
import type * as m from './models';

@Injectable({ providedIn: 'root' })
export class LeadsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${API}/leads`;

  list = (query: Query) => this.http.get<m.Paged<m.Lead>>(this.url, { params: toParams(query) });
  get = (id: string) => this.http.get<m.Lead>(`${this.url}/${id}`);
  create = (body: m.CreateLead) => this.http.post<m.Lead>(this.url, body);
  update = (id: string, body: m.UpdateLead) => this.http.put<m.Lead>(`${this.url}/${id}`, body);
  archive = (id: string) => this.http.delete<void>(`${this.url}/${id}`);
  changeStatus = (lead: m.Lead, status: m.LeadStatus) =>
    this.http.put<m.Lead>(`${this.url}/${lead.id}/status`, { status, version: lead.version });
  assign = (lead: m.Lead, ownerId: string | null) =>
    this.http.put<m.Lead>(`${this.url}/${lead.id}/owner`, { ownerId, version: lead.version });
  convert = (id: string, body: m.ConvertLead) => this.http.post<m.ConvertLeadResult>(`${this.url}/${id}/convert`, body);
  history = (id: string) => this.http.get<m.AuditEntry[]>(`${this.url}/${id}/history`);
  bulk = (body: m.BulkUpdateLeads) => this.http.post<m.BulkResult>(`${this.url}/bulk`, body);

  import(file: File) {
    const body = new FormData();
    body.append('file', file);
    return this.http.post<m.ImportResult>(`${this.url}/import`, body);
  }
}
