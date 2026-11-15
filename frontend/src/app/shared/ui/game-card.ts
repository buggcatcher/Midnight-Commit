import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { GameSummary } from '../../core/models/game.models';
import { FavoriteButton } from './favorite-button';
import { FALLBACK_IMAGE, ImgFallback } from './img-fallback';
import { RatingBadge } from './rating-badge';

@Component({
  selector: 'app-game-card',
  imports: [RouterLink, RatingBadge, ImgFallback, FavoriteButton],
  template: `
    <a
      class="card"
      [routerLink]="['/games', game().id]"
      (mousemove)="tilt($event)"
      (mouseleave)="resetTilt($event)"
      (blur)="resetTilt($event)"
    >
      <div class="card__cover">
        <!-- Senza copertina, o se non si carica, si mostra public/fallback.png -->
        <img
          appFallback
          [src]="game().coverUrl ?? fallback"
          [alt]="'Copertina di ' + game().name"
          loading="lazy"
          decoding="async"
        />
        <app-rating-badge class="card__rating" [value]="game().rating" />
      </div>
      <div class="card__body">
        <h3 class="card__title">{{ game().name }}</h3>
        <p class="card__meta">
          {{ year() ?? 'Data n.d.' }}
          @if (game().platforms.length) {
            · {{ platformsLabel() }}
          }
        </p>
      </div>
    </a>
    <!-- Fuori dal link: un pulsante dentro un <a> non è HTML valido -->
    @if (auth.isLoggedIn()) {
      <app-favorite-button class="card__fav" [gameId]="game().id" [gameName]="game().name" />
    }
  `,
  styles: `
          :host {
            position: relative;
            display: block;
            height: 100%;
          }

          .card__fav {
            position: absolute;
            top: 0.5rem;
            right: 0.5rem;
            z-index: 1;
          }

          .card {
            --rotate-x: 0deg;
            --rotate-y: 0deg;

            display: flex;
            flex-direction: column;
            height: 340px;
            background: var(--surface);
            border-radius: var(--radius);
            overflow: hidden;
            color: inherit;
            text-decoration: none;
            transform: perspective(900px) rotateX(var(--rotate-x)) rotateY(var(--rotate-y));
            transform-style: preserve-3d;
            transition: transform 0.15s ease, box-shadow 0.15s ease;
          }

          .card:hover,
          .card:focus-visible {
            box-shadow: var(--shadow);
          }

          @media (prefers-reduced-motion: reduce) {
            .card {
              transform: none;
              transition: box-shadow 0.15s ease;
            }
          }

          /* Copertina con dimensioni identiche */
          .card__cover {
            position: relative;
            width: 100%;
            aspect-ratio: 3 / 4;
            flex-shrink: 0;
            overflow: hidden;
            background: var(--bg-elevated);
          }

          .card__cover img {
            width: 100%;
            height: 100%;
            object-fit: cover;
          }

          /* Corpo della card */
          .card__body {
            padding: 0.6rem 0.75rem 0.8rem;
            flex: 1;
            min-height: 75px;
          }

          .card__title {
            font-size: 0.95rem;
            margin: 0 0 0.2rem;
            display: -webkit-box;
            -webkit-line-clamp: 2;
            -webkit-box-orient: vertical;
            overflow: hidden;
            min-height: 2.28em;
          }

          .card__meta {
            margin: 0;
            font-size: 0.8rem;
            color: var(--text-muted);
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
          }
  `,
})
export class GameCard {
  readonly game = input.required<GameSummary>();

  protected readonly year = computed(() => this.game().releaseDate?.slice(0, 4) ?? null);
  protected readonly auth = inject(AuthService);
  protected readonly fallback = FALLBACK_IMAGE;
  protected readonly platformsLabel = computed(() => {
    const platforms = this.game().platforms;
    return platforms.length > 3 ? `${platforms.slice(0, 3).join(', ')} +${platforms.length - 3}` : platforms.join(', ');
  });

  protected tilt(event: MouseEvent): void {
    const card = event.currentTarget as HTMLElement;
    const rect = card.getBoundingClientRect();
    const x = event.clientX - rect.left;
    const y = event.clientY - rect.top;
    const centerX = rect.width / 2;
    const centerY = rect.height / 2;

    card.style.setProperty('--rotate-x', `${((centerY - y) / centerY) * 8}deg`);
    card.style.setProperty('--rotate-y', `${((x - centerX) / centerX) * 8}deg`);
  }

  protected resetTilt(event: Event): void {
    const card = event.currentTarget as HTMLElement;
    card.style.setProperty('--rotate-x', '0deg');
    card.style.setProperty('--rotate-y', '0deg');
  }
}
