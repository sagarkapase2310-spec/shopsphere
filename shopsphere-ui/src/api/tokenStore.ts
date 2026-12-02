// The access token is kept ONLY in memory (a normal variable).
// It is NOT saved in localStorage, so a malicious script cannot steal it from there.
// When the page is reloaded the variable is empty, so we ask /api/auth/refresh for a new one
// (the refresh token is in an HttpOnly cookie).

let accessToken: string | null = null;

export function getAccessToken(): string | null {
  return accessToken;
}

export function setAccessToken(token: string | null): void {
  accessToken = token;
}

// The AuthProvider puts a function here.
// apiClient calls it when the session is over (refresh failed), so the UI can log the user out.
let sessionExpiredHandler: (() => void) | null = null;

export function setSessionExpiredHandler(handler: (() => void) | null): void {
  sessionExpiredHandler = handler;
}

export function notifySessionExpired(): void {
  if (sessionExpiredHandler) {
    sessionExpiredHandler();
  }
}
