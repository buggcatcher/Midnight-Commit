/**
 * Utente collegato, come lo restituisce GET /api/v1/auth/me (AuthUserDto nel backend).
 * I nomi sono in camelCase perché ASP.NET serializza così le proprietà C# (DisplayName → displayName).
 */
export interface AuthUser {
  id: number;
  /** Nome univoco (per Twitch: il login, minuscolo). */
  username: string;
  /** Nome da mostrare (per Twitch: con le maiuscole). Può mancare. */
  displayName: string | null;
  avatarUrl: string | null;
  email: string | null;
}
