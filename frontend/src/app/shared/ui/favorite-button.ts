import { Component, computed, inject, input } from '@angular/core';
import { AuthService } from '../../core/auth/auth.service';
import { FavoritesStore } from '../../core/favorites/favorites.store';

/**
 * Cuore per aggiungere/togliere un gioco dai preferiti.
 * - variant "icon": tondo sopra la copertina delle card;
 * - variant "full": pulsante con testo, per la scheda del gioco.
 * Se nessuno è collegato il clic avvia il login con Twitch.
 */
@Component({
  selector: 'app-favorite-button',
  template: `
    <button
      type="button"
      class="fav"
      [class.fav--icon]="variant() === 'icon'"
      [class.btn]="variant() === 'full'"
      [class.is-on]="active()"
      [attr.aria-pressed]="auth.isLoggedIn() ? active() : null"
      [attr.aria-label]="variant() === 'icon' ? label() : null"
      [title]="label()"
      [disabled]="busy()"
      (click)="toggle($event)"
    >
      <span class="fav__heart" aria-hidden="true">{{ active() ? '♥' : '♡' }}</span>
      @if (variant() === 'full') {
        <span>{{ text() }}</span>
      }
    </button>
  `,
  styles: `
    .fav {
      display: inline-flex;
      align-items: center;
      gap: 0.45rem;
      font: inherit;
      cursor: pointer;
    }
    .fav__heart {
      font-size: 1.2rem;
      line-height: 1;
    }
    .fav.is-on .fav__heart {
      color: #ff5c7a;
    }
    .fav--icon {
      justify-content: center;
      width: 2.25rem;
      height: 2.25rem;
      padding: 0;
      border: 1px solid color-mix(in srgb, var(--border) 70%, transparent);
      border-radius: 50%;
      color: var(--text);
      background: color-mix(in srgb, var(--bg) 70%, transparent);
      backdrop-filter: blur(4px);
      transition: transform 0.15s ease, background 0.15s ease;
    }
    .fav--icon:hover:not(:disabled),
    .fav--icon:focus-visible {
      transform: scale(1.08);
      background: var(--bg-elevated);
    }
    .fav:disabled {
      cursor: progress;
      opacity: 0.7;
    }
  `,
})
export class FavoriteButton {
  readonly gameId = input.required<number>();
  readonly gameName = input('');
  readonly variant = input<'icon' | 'full'>('icon');

  protected readonly auth = inject(AuthService);
  private readonly favorites = inject(FavoritesStore);

  protected readonly active = computed(() => this.favorites.has(this.gameId()));
  protected readonly busy = computed(() => this.favorites.isBusy(this.gameId()));
  protected readonly text = computed(() => {
    if (!this.auth.isLoggedIn()) {
      return 'Accedi per salvarlo nei preferiti';
    }
    return this.active() ? 'Nei preferiti' : 'Aggiungi ai preferiti';
  });
  protected readonly label = computed(() => {
    const name = this.gameName() ? ` ${this.gameName()}` : '';
    return this.active() ? `Rimuovi${name} dai preferiti` : `Aggiungi${name} ai preferiti`;
  });

  protected toggle(event: Event): void {
    // La card è un link: il clic sul cuore non deve aprire la scheda del gioco.
    event.preventDefault();
    event.stopPropagation();
    this.favorites.toggle(this.gameId());
  }
}
