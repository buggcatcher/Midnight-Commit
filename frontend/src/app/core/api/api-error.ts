import { HttpErrorResponse } from '@angular/common/http';

/**
 * Traduce un errore HTTP in un messaggio per l'utente.
 * Il backend risponde con Problem Details (RFC 9457): { title, detail, status, errors? }.
 */
export function describeApiError(error: unknown): string {
  // Le resource di Angular incapsulano gli errori che non sembrano Error in
  // ResourceWrappedError, con l'errore originale in `cause`.
  if (!(error instanceof HttpErrorResponse) && error instanceof Error && error.cause instanceof HttpErrorResponse) {
    error = error.cause;
  }
  if (!(error instanceof HttpErrorResponse)) {
    return 'Si è verificato un errore imprevisto.';
  }
  if (error.status === 0) {
    return 'Il server non è raggiungibile. Il backend è avviato?';
  }
  if (error.status === 404) {
    return 'Contenuto non trovato.';
  }
  if (error.status === 429) {
    return 'Troppe richieste in poco tempo: riprova tra qualche secondo.';
  }

  const problem = error.error as { title?: string; detail?: string } | null;
  return problem?.detail ?? problem?.title ?? `Errore ${error.status}.`;
}

/** Stato minimo di una resource Angular (resource/rxResource/httpResource). */
interface ResourceLike<T> {
  hasValue(): boolean;
  value(): T | undefined;
  error(): unknown;
}

/**
 * Valore della resource o un fallback. Da Angular 20 `value()` lancia un'eccezione
 * se la resource è in errore: questo helper evita di doverlo ricordare in ogni template.
 */
export function valueOr<T>(resource: ResourceLike<T>, fallback: T): T {
  return resource.hasValue() ? (resource.value() as T) : fallback;
}

/** Messaggio d'errore leggibile della resource, oppure null se non è in errore. */
export function errorOf(resource: ResourceLike<unknown>): string | null {
  const error = resource.error();
  return error ? describeApiError(error) : null;
}
