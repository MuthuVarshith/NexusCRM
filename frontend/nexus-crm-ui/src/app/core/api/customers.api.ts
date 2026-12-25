import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { API, Query, toParams } from './http';
import type * as m from './models';

@Injectable({ providedIn: 'root' })
export class ContactsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${API}/contacts`;

  list = (query: Query) => this.http.get<m.Paged<m.Contact>>(this.url, { params: toParams(query) });
  get = (id: string) => this.http.get<m.Contact>(`${this.url}/${id}`);
  create = (body: m.SaveContact) => this.http.post<m.Contact>(this.url, body);
  update = (id: string, body: m.SaveContact) => this.http.put<m.Contact>(`${this.url}/${id}`, body);
  archive = (id: string) => this.http.delete<void>(`${this.url}/${id}`);
  history = (id: string) => this.http.get<m.AuditEntry[]>(`${this.url}/${id}/history`);
  tags = () => this.http.get<string[]>(`${this.url}/tags`);
}

@Injectable({ providedIn: 'root' })
export class CompaniesApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${API}/companies`;

  list = (query: Query) => this.http.get<m.Paged<m.Company>>(this.url, { params: toParams(query) });
  get = (id: string) => this.http.get<m.Company>(`${this.url}/${id}`);
  create = (body: m.SaveCompany) => this.http.post<m.Company>(this.url, body);
  update = (id: string, body: m.SaveCompany) => this.http.put<m.Company>(`${this.url}/${id}`, body);
  archive = (id: string) => this.http.delete<void>(`${this.url}/${id}`);
  history = (id: string) => this.http.get<m.AuditEntry[]>(`${this.url}/${id}/history`);
}
