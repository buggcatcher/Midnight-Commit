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
    :host { display: block; }
    .card {
      display: flex;
      flex-direction: column;
      height: 100%;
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
    .card__cover {
      position: relative;
      aspect-ratio: 3 / 4;
      background: var(--bg-elevated);
    }
    .card__cover img {
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
    .card__placeholder {
      display: grid;
      place-items: center;
      height: 100%;
      font-size: 3rem;
      font-weight: 800;
      color: var(--border);
    }
    .card__rating {
      position: absolute;
      top: 0.5rem;
      right: 0.5rem;
    }
    .card__body { padding: 0.6rem 0.75rem 0.8rem; }
    .card__title {
      font-size: 0.95rem;
      margin: 0 0 0.2rem;
      display: -webkit-box;
      -webkit-line-clamp: 2;
      -webkit-box-orient: vertical;
      overflow: hidden;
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
