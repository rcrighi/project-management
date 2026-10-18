const KEY = 'kronyx.endpoint'

/** Endpoint da API configurável pelo usuário; vazio = padrão (mesma origem, via proxy). */
export class EndpointSettings {
  constructor(private readonly store: Storage = localStorage) {}

  get(): string {
    return this.store.getItem(KEY) ?? ''
  }

  set(url: string): void {
    this.store.setItem(KEY, url.trim().replace(/\/$/, ''))
  }

  restoreDefault(): void {
    this.store.removeItem(KEY)
  }
}
