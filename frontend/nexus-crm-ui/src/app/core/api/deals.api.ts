import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { API, Query, toParams } from './http';
import type * as m from './models';

@Injectable({ providedIn: 'root' })
export class DealsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${API}/deals`;

  list = (query: Query) => this.http.get<m.Paged<m.Deal>>(this.url, { params: toParams(query) });
  get = (id: string) => this.http.get<m.Deal>(`${this.url}/${id}`);
  create = (body: m.SaveDeal) => this.http.post<m.Deal>(this.url, body);
  update = (id: string, body: m.SaveDeal) => this.http.put<m.Deal>(`${this.url}/${id}`, body);
  archive = (id: string) => this.http.delete<void>(`${this.url}/${id}`);
  move = (deal: { id: string; version: number }, stageId: string, afterDealId: string | null, lostReason: string | null = null) =>
    this.http.put<m.Deal>(`${this.url}/${deal.id}/stage`, { stageId, afterDealId, lostReason, version: deal.version });
  close = (deal: { id: string; version: number }, won: boolean, lostReason: string | null) =>
    this.http.put<m.Deal>(`${this.url}/${deal.id}/outcome`, { won, lostReason, version: deal.version });
  assign = (deal: m.Deal, ownerId: string | null) =>
    this.http.put<m.Deal>(`${this.url}/${deal.id}/owner`, { ownerId, version: deal.version });
  stages = (id: string) => this.http.get<m.StageHistory[]>(`${this.url}/${id}/stages`);
  history = (id: string) => this.http.get<m.AuditEntry[]>(`${this.url}/${id}/history`);
}

@Injectable({ providedIn: 'root' })
export class PipelinesApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${API}/pipelines`;

  list = () => this.http.get<m.Pipeline[]>(this.url);
  create = (body: m.SavePipeline) => this.http.post<m.Pipeline>(this.url, body);
  update = (id: string, body: m.SavePipeline) => this.http.put<m.Pipeline>(`${this.url}/${id}`, body);
  remove = (id: string) => this.http.delete<void>(`${this.url}/${id}`);
  board = (id: string, ownerId: string | null) =>
    this.http.get<m.Board>(`${this.url}/${id}/board`, { params: toParams({ ownerId }) });
}
