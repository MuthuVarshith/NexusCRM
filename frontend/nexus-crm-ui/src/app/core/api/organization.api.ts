import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { API } from './http';
import type * as m from './models';

@Injectable({ providedIn: 'root' })
export class OrganizationApi {
  private readonly http = inject(HttpClient);

  current = () => this.http.get<m.Organization>(`${API}/organizations/current`);
  update = (body: m.UpdateOrganization) => this.http.put<m.Organization>(`${API}/organizations/current`, body);
  roles = () => this.http.get<m.RolePermissions[]>(`${API}/organizations/current/roles`);
  updateRole = (role: m.TenantRole, permissions: m.Permission[]) =>
    this.http.put<void>(`${API}/organizations/current/roles/${role}`, { permissions });

  members = () => this.http.get<m.Member[]>(`${API}/members`);
  memberOptions = () => this.http.get<m.MemberOption[]>(`${API}/members/options`);
  updateMember = (userId: string, role: m.TenantRole, isActive: boolean) =>
    this.http.put<void>(`${API}/members/${userId}`, { role, isActive });
  invitations = () => this.http.get<m.Invitation[]>(`${API}/members/invitations`);
  invite = (email: string, role: m.TenantRole) => this.http.post<void>(`${API}/members/invitations`, { email, role });
  revokeInvitation = (id: string) => this.http.delete<void>(`${API}/members/invitations/${id}`);

  teams = () => this.http.get<m.Team[]>(`${API}/teams`);
  createTeam = (body: m.SaveTeam) => this.http.post<{ id: string }>(`${API}/teams`, body);
  updateTeam = (id: string, body: m.SaveTeam) => this.http.put<void>(`${API}/teams/${id}`, body);
  removeTeam = (id: string) => this.http.delete<void>(`${API}/teams/${id}`);
}
