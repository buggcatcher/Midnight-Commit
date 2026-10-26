import { Component, inject, signal } from '@angular/core';
import { ApiService, RandomGame } from './core/api.service';

@Component({
  selector: 'app-root',
  standalone: true,
  templateUrl: './app.component.html',
  styleUrl: './app.component.css',
})
export class AppComponent {
  private api = inject(ApiService);

  hello = signal<string>('—');
  sum = signal<string>('—');
  game = signal<RandomGame | null>(null);
  error = signal<string | null>(null);

  loadHello(): void {
    this.error.set(null);
    this.api.hello().subscribe({
      next: (res) => this.hello.set(res.message),
      error: (e) => this.error.set('Errore /api/hello: ' + e.message),
    });
  }

  loadSum(): void {
    this.error.set(null);
    this.api.sum().subscribe({
      next: (res) => this.sum.set(`${res.a} + ${res.b} = ${res.result}`),
      error: (e) => this.error.set('Errore /api/sum: ' + e.message),
    });
  }

  loadRandomGame(): void {
    this.error.set(null);
    this.api.randomGame().subscribe({
      next: (g) => this.game.set(g),
      error: (e) => this.error.set('Errore /api/games/random: ' + e.message),
    });
  }
}
