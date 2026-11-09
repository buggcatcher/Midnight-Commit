import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { GameSummary } from '../../core/models/game.models';
import { GameCard } from './game-card';

/**
 * "Scaffale" orizzontale di giochi, come le righe della home di uno store.
 * Su mobile scorre in orizzontale con scroll-snap; da tablet in su diventa una griglia.
 */
@Component({
  selector: 'app-game-shelf',
  imports: [GameCard, RouterLink],
  template: `
    <section class="section" [attr.aria-labelledby]="headingId()">
      <header class="section__header">
        <h2 class="section__title" [id]="headingId()">{{ title() }}</h2>
        @if (moreLink(); as link) {
          <a [routerLink]="link.path" [queryParams]="link.query">Vedi tutti →</a>
        }
      </header>

      @if (error(); as message) {
        <p class="state state--error">{{ message }}</p>
      } @else if (loading()) {
        <div class="shelf" aria-busy="true">
          @for (i of placeholders; track i) {
            <div class="shelf__item skeleton placeholder"></div>
          }
        </div>
      } @else if (games().length === 0) {
        <p class="state">Nessun gioco da mostrare.</p>
      } @else {
        <ul class="shelf" role="list">
          @for (game of games(); track game.id) {
            <li class="shelf__item"><app-game-card [game]="game" /></li>
          }
        </ul>
      }
    </section>
  `,
  styles: `
    .shelf {
      display: grid;
      grid-auto-flow: column;
      grid-auto-columns: 180px;
      gap: 1rem;
      overflow-x: auto;
      scroll-snap-type: x mandatory;
      padding: 0 0 0.75rem;
      margin: 0;
      list-style: none;
    }

    .shelf__item {
      width: 180px;
      height: 100%;
      scroll-snap-align: start;
    }
    .placeholder { aspect-ratio: 3 / 4.6; }
    @media (min-width: 600px) {
      .shelf {
        grid-auto-columns: 200px;
      }

      .shelf__item {
        width: 200px;
      }
    }

    @media (min-width: 1000px) {
      .shelf {
        grid-auto-flow: row;
        grid-template-columns: repeat(6, minmax(0, 1fr));
        overflow: visible;
      }

      .shelf__item {
        width: auto;
      }
    }
  `,
})
export class GameShelf {
  readonly title = input.required<string>();
  readonly games = input<GameSummary[]>([]);
  readonly loading = input(false);
  readonly error = input<string | null>(null);
  readonly moreLink = input<{ path: string; query?: Record<string, string> } | null>(null);

  protected readonly placeholders = [1, 2, 3, 4, 5, 6];
  protected readonly headingId = computed(() => 'shelf-' + this.title().toLowerCase().replace(/[^a-z0-9]+/g, '-'));
}
