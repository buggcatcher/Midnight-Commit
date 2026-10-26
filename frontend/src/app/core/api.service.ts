import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface HelloResponse {
  message: string;
}

export interface SumResponse {
  a: number;
  b: number;
  result: number;
}

export interface RandomGame {
  id: number;
  name: string;
  backgroundImage: string | null;
}

@Injectable({ providedIn: 'root' })
export class ApiService {
  private http = inject(HttpClient);

  // Grazie al proxy (proxy.conf.json) le chiamate a /api vanno al backend su :5000
  private readonly base = '/api';

  hello(): Observable<HelloResponse> {
    return this.http.get<HelloResponse>(`${this.base}/hello`);
  }

  // Somma server-authoritative: chiediamo al server, il server calcola 2+2.
  sum(): Observable<SumResponse> {
    return this.http.get<SumResponse>(`${this.base}/sum`);
  }

  // Variante: inviamo gli operandi, ma e' sempre il server a calcolare il risultato.
  sumOf(a: number, b: number): Observable<SumResponse> {
    return this.http.post<SumResponse>(`${this.base}/sum`, { a, b });
  }

  // Gioco casuale: il nostro backend chiama RAWG (tenendo nascosta la chiave).
  randomGame(): Observable<RandomGame> {
    return this.http.get<RandomGame>(`${this.base}/games/random`);
  }
}
