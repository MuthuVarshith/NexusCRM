import { inject, Injectable, signal } from '@angular/core';
import type { HubConnection } from '@microsoft/signalr';
import { firstValueFrom, Subject } from 'rxjs';
import { NotificationsApi } from '../api/engagement.api';
import type { Notification } from '../api/models';

/** Unread count and live arrivals. The REST API stays the source of truth; the live connection only adds to it. */
@Injectable({ providedIn: 'root' })
export class NotificationStore {
  private readonly api = inject(NotificationsApi);
  private connection: HubConnection | null = null;
  private readonly count = signal(0);
  private readonly arrivals = new Subject<Notification>();

  readonly unread = this.count.asReadonly();
  readonly arrived$ = this.arrivals.asObservable();

  async start(): Promise<void> {
    if (this.connection) return;
    void this.refreshCount();
    const { HubConnectionBuilder, LogLevel } = await import('@microsoft/signalr');
    this.connection = new HubConnectionBuilder()
      .withUrl('/hubs/notifications')
      .withAutomaticReconnect([0, 2000, 10_000, 30_000, 60_000])
      .configureLogging(LogLevel.None)
      .build();
    this.connection.on('NotificationReceived', (notification: Notification) => {
      this.count.update((n) => n + 1);
      this.arrivals.next(notification);
    });
    // Whatever arrived while disconnected is only known to the server.
    this.connection.onreconnected(() => void this.refreshCount());
    await this.connection.start().catch(() => undefined);
  }

  async refreshCount(): Promise<void> {
    try {
      this.count.set((await firstValueFrom(this.api.unreadCount())).count);
    } catch {
      // The badge is a convenience; the next refresh corrects it.
    }
  }

  async markRead(id: string): Promise<void> {
    await firstValueFrom(this.api.markRead(id));
    this.count.update((n) => Math.max(0, n - 1));
  }

  async markAllRead(): Promise<void> {
    await firstValueFrom(this.api.markAllRead());
    this.count.set(0);
  }

  async stop(): Promise<void> {
    await this.connection?.stop();
    this.connection = null;
  }
}
