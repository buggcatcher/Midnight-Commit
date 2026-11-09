import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { GameSummary } from '../../core/models/game.models';
import { RatingBadge } from './rating-badge';

@Component({
  selector: 'app-game-card',
  imports: [RouterLink, RatingBadge],
  template: `
    <a class="card" [routerLink]="['/games', game().id]">
      <div class="card__cover">
        @if (game().coverUrl; as cover) {
          <img [src]="cover" [alt]="'Copertina di ' + game().name" loading="lazy" decoding="async" />
        } @else {
          <span class="card__placeholder" aria-hidden="true">{{ initial() }}</span>
        }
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
  `,
  styles: `
          :host {
            display: block;
            height: 100%;
          }

          .card {
            display: flex;
            flex-direction: column;
            height: 340px;
            background: var(--surface);
            border-radius: var(--radius);
            overflow: hidden;
            color: inherit;
            text-decoration: none;
            transition: transform 0.15s ease, box-shadow 0.15s ease;
          }

          .card:hover,
          .card:focus-visible {
            transform: translateY(-3px);
            box-shadow: var(--shadow);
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
  protected readonly initial = computed(() => this.game().name.charAt(0).toUpperCase());
  protected readonly platformsLabel = computed(() => {
    const platforms = this.game().platforms;
    return platforms.length > 3 ? `${platforms.slice(0, 3).join(', ')} +${platforms.length - 3}` : platforms.join(', ');
  });
}
