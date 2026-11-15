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
  private screenshotIndex = 0;
  private touchStartX: number | null = null;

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
    try {
      const host = new URL(url).hostname;
      return `https://www.google.com/s2/favicons?domain=${encodeURIComponent(host)}&sz=64`;
    } catch {
      return '/favicon.ico';
    }
  }

  protected iconFallback(event: Event): void {
    const image = event.target as HTMLImageElement;
    image.onerror = null;
    image.src = '/favicon.ico';
  }

  protected openScreenshot(shot: Screenshot, index: number): void {
    this.screenshotIndex = index;
    this.lightbox.set(shot);
    this.dialog()?.nativeElement.showModal();
  }

  protected navigateScreenshot(delta: number): void {
    const screenshots = this.game.hasValue() ? this.game.value().screenshots : [];
    if (!screenshots.length) return;

    this.screenshotIndex = (this.screenshotIndex + delta + screenshots.length) % screenshots.length;
    this.lightbox.set(screenshots[this.screenshotIndex]);
  }

  protected onLightboxTouchStart(event: TouchEvent): void {
    this.touchStartX = event.changedTouches[0]?.clientX ?? null;
  }

  protected onLightboxTouchEnd(event: TouchEvent): void {
    if (this.touchStartX === null) return;
    const endX = event.changedTouches[0]?.clientX;
    const deltaX = endX === undefined ? 0 : endX - this.touchStartX;
    this.touchStartX = null;
    if (Math.abs(deltaX) >= 50) this.navigateScreenshot(deltaX < 0 ? 1 : -1);
  }

  protected onLightboxClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.closeScreenshot();
  }

  protected closeScreenshot(): void {
    this.dialog()?.nativeElement.close();
    this.lightbox.set(null);
    this.touchStartX = null;
  }
}
