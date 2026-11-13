import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { errorOf } from '../../core/api/api-error';
import { AuthService } from '../../core/auth/auth.service';
import { FavoritesStore } from '../../core/favorites/favorites.store';
import { GameCard } from '../../shared/ui/game-card';

@Component({
  selector: 'app-favorites-page',
  imports: [GameCard, RouterLink],
  template: `
    <div class="container page">
      <header class="section__header">
        <h1 class="section__title">I tuoi preferiti</h1>
        @if (games().length > 0) {
          <span class="count">{{ games().length }} {{ games().length === 1 ? 'gioco' : 'giochi' }}</span>
        }
      </header>

      @if (!auth.ready()) {
        <div class="game-grid" aria-busy="true">
          @for (i of placeholders; track i) {
            <div class="skeleton placeholder"></div>
          }
        </div>
      } @else if (!auth.isLoggedIn()) {
        <div class="empty">
          <p class="state">Accedi per salvare i giochi che ti interessano e ritrovarli qui.</p>
          <a class="btn btn--primary" [href]="auth.loginUrl('/favorites')">Accedi con Twitch</a>
        </div>
      } @else if (errorOf(list); as message) {
        <p class="state state--error" role="alert">{{ message }}</p>
        <button type="button" class="btn" (click)="list.reload()">Riprova</button>
      } @else if (list.isLoading() && !list.hasValue()) {
        <div class="game-grid" aria-busy="true">
          @for (i of placeholders; track i) {
            <div class="skeleton placeholder"></div>
          }
        </div>
      } @else if (games().length === 0) {
        <div class="empty">
          <p class="state">Non hai ancora preferiti. Premi ♡ sulla copertina di un gioco per aggiungerlo.</p>
          <a class="btn btn--primary" routerLink="/games">Sfoglia il catalogo</a>
        </div>
      } @else {
        <ul class="game-grid" role="list">
          @for (game of games(); track game.id) {
            <li><app-game-card [game]="game" /></li>
          }
        </ul>
      }
    </div>
  `,
  styles: `
    .count {
      color: var(--text-muted);
      font-size: 0.9rem;
    }
    .empty {
      display: grid;
      justify-items: start;
      gap: 1rem;
    }
    .placeholder {
      aspect-ratio: 3 / 4.6;
    }
  `,
})
export class FavoritesPage {
  protected readonly auth = inject(AuthService);
  private readonly favorites = inject(FavoritesStore);

  /** Si carica solo con un utente collegato; cambia utente → si ricarica. */
  protected readonly list = rxResource({
    params: () => this.auth.user()?.id,
    stream: () => this.favorites.list(),
  });

  /** Un gioco tolto dai preferiti (cuore) sparisce subito, senza ricaricare la lista. */
  protected readonly games = computed(() =>
    !this.list.hasValue()
      ? []
      : this.favorites.loaded()
        ? this.list.value().filter((g) => this.favorites.has(g.id))
        : this.list.value(),
  );

  protected readonly placeholders = [1, 2, 3, 4, 5, 6];
  protected readonly errorOf = errorOf;
}
