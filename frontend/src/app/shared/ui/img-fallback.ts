import { Directive, ElementRef, inject, input } from '@angular/core';

/** Immagine mostrata quando una copertina o uno screenshot non si carica (file in public/). */
export const FALLBACK_IMAGE = '/fallback.png';

/**
 * <img appFallback [src]="url">: se il caricamento fallisce (per esempio IGDB non ha ancora
 * generato l'immagine di un gioco appena uscito) sostituisce la sorgente con fallback.png,
 * invece di lasciare l'icona dell'immagine rotta e il testo alternativo.
 * Si applica una sola volta: se mancasse anche il fallback non si entra in un ciclo di errori.
 */
@Directive({
  selector: 'img[appFallback]',
  host: { '(error)': 'onError()' },
})
export class ImgFallback {
  /** Sorgente alternativa; vuota = fallback.png. */
  readonly appFallback = input<string>('');

  private readonly img = inject<ElementRef<HTMLImageElement>>(ElementRef).nativeElement;

  protected onError(): void {
    const fallback = this.appFallback() || FALLBACK_IMAGE;
    if (this.img.dataset['fallback'] === 'applied') {
      return;
    }
    this.img.dataset['fallback'] = 'applied';
    this.img.src = fallback;
  }
}
