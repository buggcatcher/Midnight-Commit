import { HttpErrorResponse } from '@angular/common/http';
import { describeApiError } from './api-error';

describe('describeApiError', () => {
  it('usa il campo detail dei Problem Details', () => {
    const error = new HttpErrorResponse({
      status: 503,
      error: { title: 'Catalogo temporaneamente non disponibile', detail: 'IGDB non è raggiungibile.' },
    });
    expect(describeApiError(error)).toBe('IGDB non è raggiungibile.');
  });

  it('riconosce il backend spento (status 0)', () => {
    expect(describeApiError(new HttpErrorResponse({ status: 0 }))).toContain('backend');
  });

  it('gestisce errori non HTTP', () => {
    expect(describeApiError(new Error('boom'))).toBe('Si è verificato un errore imprevisto.');
  });
});
