import { Component } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { Logo } from '../../core/layout/logo';

@Component({
  imports: [RouterLink, RouterOutlet, Logo],
  template: `
    <main>
      <a routerLink="/login" aria-label="NexusCRM"><app-logo /></a>
      <div class="form"><router-outlet /></div>
    </main>
    <aside aria-hidden="true">
      <p>Every deal, from the first hello to the signature.</p>
      <div class="flow">
        @for (row of rows; track $index) {
          <div [style.margin-left.%]="row.offset">
            @for (width of row.widths; track $index; let last = $last) {
              <span
                [class.won]="last"
                [style.width.px]="width"
                [style.--fill]="last ? 'var(--signal)' : 'var(--stage-' + ($index + 1) + ')'"
              ></span>
            }
          </div>
        }
      </div>
    </aside>
  `,
  styles: `
    :host {
      display: grid;
      grid-template-columns: minmax(420px, 5fr) 6fr;
      min-height: 100dvh;
      background: var(--sheet);
    }
    main {
      display: flex;
      flex-direction: column;
      padding: 28px 40px;
    }
    main > a:hover {
      text-decoration: none;
    }
    .form {
      width: min(400px, 100%);
      margin: auto;
      padding: 32px 0;
    }
    aside {
      display: flex;
      flex-direction: column;
      justify-content: space-between;
      gap: 40px;
      margin: 8px;
      padding: 56px 0 56px 56px;
      overflow: hidden;
      border-radius: 18px;
      background: var(--canvas);
    }
    aside p {
      max-width: 13ch;
      font-size: clamp(2rem, 3.6vw, 3.25rem);
      font-stretch: 88%;
      font-weight: 600;
      line-height: 1.06;
      letter-spacing: -0.03em;
    }
    .flow {
      display: grid;
      gap: 12px;
    }
    .flow div {
      display: flex;
      width: max-content;
    }
    .flow span {
      --notch: 17px;
      height: 58px;
      margin-left: calc(4px - var(--notch));
      background: var(--fill);
      clip-path: polygon(0 0, calc(100% - var(--notch)) 0, 100% 50%, calc(100% - var(--notch)) 100%, 0 100%, var(--notch) 50%);
    }
    .flow span.won {
      animation: arrive 700ms 250ms cubic-bezier(0.2, 0.8, 0.2, 1) backwards;
    }
    @keyframes arrive {
      from {
        opacity: 0;
        transform: translateX(-46px);
      }
    }
    @media (max-width: 900px) {
      :host {
        grid-template-columns: minmax(0, 1fr);
      }
      main {
        padding: 22px 20px;
      }
      aside {
        display: none;
      }
    }
  `,
})
export class AuthLayout {
  protected readonly rows = [
    { offset: 0, widths: [150, 96, 128, 84, 120] },
    { offset: 9, widths: [92, 170, 74, 140, 96] },
    { offset: 3, widths: [210, 70, 110, 66, 150] },
    { offset: 14, widths: [80, 124, 160, 92, 84] },
  ];
}
