import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { API, Query, toParams } from './http';
import type * as m from './models';

@Injectable({ providedIn: 'root' })
export class ActivitiesApi {
  private readonly http = inject(HttpClient);

  list = (query: Query) => this.http.get<m.Paged<m.Activity>>(`${API}/activities`, { params: toParams(query) });
  create = (body: m.SaveActivity) => this.http.post<{ id: string }>(`${API}/activities`, body);
  update = (id: string, body: m.SaveActivity) => this.http.put<void>(`${API}/activities/${id}`, body);
  createNote = (body: m.SaveNote) => this.http.post<{ id: string }>(`${API}/notes`, body);
  updateNote = (id: string, body: m.SaveNote) => this.http.put<void>(`${API}/notes/${id}`, body);
  remove = (item: m.Activity) =>
    this.http.delete<void>(`${API}/${item.type === 'Note' ? 'notes' : 'activities'}/${item.id}`);
}

@Injectable({ providedIn: 'root' })
export class TasksApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${API}/tasks`;

  list = (query: Query) => this.http.get<m.Paged<m.Task>>(this.url, { params: toParams(query) });
  get = (id: string) => this.http.get<m.Task>(`${this.url}/${id}`);
  create = (body: m.SaveTask) => this.http.post<m.Task>(this.url, body);
  update = (id: string, body: m.SaveTask) => this.http.put<m.Task>(`${this.url}/${id}`, body);
  complete = (id: string, completed: boolean) => this.http.put<m.Task>(`${this.url}/${id}/completed`, { completed });
  remove = (id: string) => this.http.delete<void>(`${this.url}/${id}`);
}

@Injectable({ providedIn: 'root' })
export class NotificationsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${API}/notifications`;

  list = (query: Query) => this.http.get<m.Paged<m.Notification>>(this.url, { params: toParams(query) });
  unreadCount = () => this.http.get<{ count: number }>(`${this.url}/unread-count`);
  markRead = (id: string) => this.http.post<void>(`${this.url}/${id}/read`, null);
  markAllRead = () => this.http.post<void>(`${this.url}/read-all`, null);
}

@Injectable({ providedIn: 'root' })
export class SearchApi {
  private readonly http = inject(HttpClient);

  search = (q: string) => this.http.get<m.SearchHit[]>(`${API}/search`, { params: { q } });
}
