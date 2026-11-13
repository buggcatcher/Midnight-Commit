import { DatePipe } from '@angular/common';
import { Component, ElementRef, computed, effect, inject, input, linkedSignal, signal, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { DomSanitizer, SafeResourceUrl, Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { errorOf } from '../../core/api/api-error';
import { GamesApi } from '../../core/api/games-api.service';
import { Screenshot } from '../../core/models/game.models';
import { FavoriteButton } from '../../shared/ui/favorite-button';
import { GameShelf } from '../../shared/ui/game-shelf';
import { FALLBACK_IMAGE, ImgFallback } from '../../shared/ui/img-fallback';
import { RatingBadge } from '../../shared/ui/rating-badge';

const YOUTUBE_ID = /^[A-Za-z0-9_-]{11}$/;

@Component({
  selector: 'app-game-detail-page',
  imports: [DatePipe, RouterLink, GameShelf, RatingBadge, ImgFallback, FavoriteButton],
  templateUrl: './game-detail.page.html',
  styleUrl: './game-detail.page.css',
})
export class GameDetailPage {
  private readonly api = inject(GamesApi);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly title = inject(Title);

  /** Parametro di rotta :id (stringa, come ogni valore dell'URL). */
  readonly id = input.required<string>();

  protected readonly gameId = computed(() => {
    const n = Number(this.id());
    return Number.isInteger(n) && n > 0 ? n : undefined;
  });

  // Se params restituisce undefined la resource resta inattiva (id non valido).
  protected readonly game = rxResource({
    params: () => this.gameId(),
    stream: ({ params }) => this.api.getById(params),
  });

  protected readonly errorOf = errorOf;
  protected readonly fallback = FALLBACK_IMAGE;

  /** Video scelto dall'utente; torna a null (primo trailer) quando cambia il gioco. */
  protected readonly selectedVideo = linkedSignal<number | undefined, string | null>({
    source: this.gameId,
    computation: () => null,
  });
  protected readonly lightbox = signal<Screenshot | null>(null);
  private readonly dialog = viewChild<ElementRef<HTMLDialogElement>>('lightboxDialog');

  /**
   * Angular blocca per sicurezza gli URL dinamici negli iframe. Lo sblocchiamo solo per
   * un id YouTube validato con una regex rigorosa (e già validato anche dal backend).
   */
  protected readonly trailerUrl = computed<SafeResourceUrl | null>(() => {
    const id = this.selectedVideo() ?? (this.game.hasValue() ? this.game.value().videos[0]?.youTubeId : null);
    return id && YOUTUBE_ID.test(id)
      ? this.sanitizer.bypassSecurityTrustResourceUrl(`https://www.youtube-nocookie.com/embed/${id}`)
      : null;
  });

  constructor() {
    effect(() => {
      if (this.game.hasValue()) {
        this.title.setTitle(`MidnightCommit · ${this.game.value().name}`);
      }
    });
  }

  protected hostOf(url: string): string {
    try {
      return new URL(url).hostname.replace(/^www\./, '');
    } catch {
      return url;
    }
  }

  protected iconOf(url: string): string {
    const host = this.hostOf(url);

    if (host.includes('instagram')) return '◎';
    if (host.includes('telegram')) return '➤';
    if (host.includes('youtube')) return '▶';
    if (host.includes('twitter') || host.includes('x.com')) return '𝕏';
    if (host.includes('facebook')) return 'f';
    if (host.includes('discord')) return '☯';

    return '↗';
  }

  protected openScreenshot(shot: Screenshot): void {
    this.lightbox.set(shot);
    this.dialog()?.nativeElement.showModal();
  }

  protected closeScreenshot(): void {
    this.dialog()?.nativeElement.close();
    this.lightbox.set(null);
  }
}
