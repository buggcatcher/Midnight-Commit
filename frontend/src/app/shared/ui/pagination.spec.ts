import { TestBed } from '@angular/core/testing';
import { Pagination } from './pagination';

describe('Pagination', () => {
  async function render(page: number, totalPages: number) {
    const fixture = TestBed.createComponent(Pagination);
    fixture.componentRef.setInput('page', page);
    fixture.componentRef.setInput('totalPages', totalPages);
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    const buttons = Array.from(host.querySelectorAll('button'));
    return { fixture, host, buttons };
  }

  it('non mostra nulla con una sola pagina', async () => {
    const { host } = await render(1, 1);
    expect(host.querySelector('nav')).toBeNull();
  });

  it('mostra le pagine vicine e marca quella corrente', async () => {
    const { buttons } = await render(5, 20);
    const numbers = buttons.map((b) => b.textContent!.trim()).filter((t) => /^\d+$/.test(t));
    expect(numbers).toEqual(['3', '4', '5', '6', '7']);
    expect(buttons.find((b) => b.getAttribute('aria-current') === 'page')!.textContent!.trim()).toBe('5');
  });

  it('disabilita "Precedente" sulla prima pagina ed emette la pagina scelta', async () => {
    const { fixture, buttons } = await render(1, 3);
    const emitted: number[] = [];
    fixture.componentInstance.pageChange.subscribe((p) => emitted.push(p));

    expect(buttons[0].disabled).toBe(true);
    buttons.find((b) => b.textContent!.trim() === '2')!.click();
    expect(emitted).toEqual([2]);
  });
});
