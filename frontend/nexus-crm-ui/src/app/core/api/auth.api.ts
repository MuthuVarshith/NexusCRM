import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { API } from './http';
import type * as m from './models';

@Injectable({ providedIn: 'root' })
export class AuthApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${API}/auth`;

  /** Also hands the browser its antiforgery token, so it runs before anything else. */
  session = () => this.http.get<{ user: m.CurrentUser | null }>(`${this.url}/session`);
  register = (body: m.Register) => this.http.post<void>(`${this.url}/register`, body);
  login = (email: string, password: string, rememberMe: boolean) =>
    this.http.post<void>(`${this.url}/login`, { email, password, rememberMe });
  logout = () => this.http.post<void>(`${this.url}/logout`, null);
  forgotPassword = (email: string) => this.http.post<void>(`${this.url}/forgot-password`, { email });
  resetPassword = (email: string, token: string, newPassword: string) =>
    this.http.post<void>(`${this.url}/reset-password`, { email, token, newPassword });
  verifyEmail = (userId: string, token: string) => this.http.post<void>(`${this.url}/verify-email`, { userId, token });
  resendVerification = () => this.http.post<void>(`${this.url}/resend-verification`, null);
  updateProfile = (body: m.UpdateProfile) => this.http.put<void>(`${this.url}/profile`, body);
  changePassword = (currentPassword: string, newPassword: string) =>
    this.http.put<void>(`${this.url}/password`, { currentPassword, newPassword });
  sessions = () => this.http.get<m.Session[]>(`${this.url}/sessions`);
  revokeSession = (id: string) => this.http.delete<void>(`${this.url}/sessions/${id}`);
  switchOrganization = (organizationId: string) =>
    this.http.post<void>(`${this.url}/switch-organization`, { organizationId });
  createOrganization = (body: m.CreateOrganization) => this.http.post<{ id: string }>(`${API}/organizations`, body);
  invitation = (token: string) => this.http.get<m.InvitationPreview>(`${this.url}/invitations/${encodeURIComponent(token)}`);
  acceptInvitation = (body: { token: string; firstName: string | null; lastName: string | null; password: string | null }) =>
    this.http.post<void>(`${this.url}/invitations/accept`, body);
}
