import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FALLBACK_IMAGE, ImgFallback } from './img-fallback';

@Component({
  imports: [ImgFallback],
  template: `<img appFallback src="https://images.igdb.com/rotta.jpg" alt="Copertina" />`,
})
class Host {}

describe('ImgFallback', () => {
  it('sostituisce la sorgente con fallback.png al primo errore, una sola volta', () => {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    const img: HTMLImageElement = fixture.nativeElement.querySelector('img');

    img.dispatchEvent(new Event('error'));
    expect(img.getAttribute('src')).toBe(FALLBACK_IMAGE);

    // Se fallisse anche il fallback non si riprova all'infinito.
    img.setAttribute('src', 'altro.png');
    img.dispatchEvent(new Event('error'));
    expect(img.getAttribute('src')).toBe('altro.png');
  });
});
