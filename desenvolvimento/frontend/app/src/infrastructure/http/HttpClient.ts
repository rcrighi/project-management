export class HttpError extends Error {
  constructor(
    public readonly status: number,
    message: string,
  ) {
    super(message)
    this.name = 'HttpError'
  }
}

export interface HttpClient {
  request<T>(method: string, path: string, body?: unknown): Promise<T>
}

type Fetch = typeof fetch

export class FetchHttpClient implements HttpClient {
  constructor(
    private readonly baseUrl: string | (() => string) = '',
    private readonly fetchImpl: Fetch = (...args) => fetch(...args),
    private readonly getToken: () => string | null = () => null,
    private readonly onUnauthorized: () => void = () => {},
  ) {}

  async request<T>(method: string, path: string, body?: unknown): Promise<T> {
    const base = typeof this.baseUrl === 'function' ? this.baseUrl() : this.baseUrl
    const token = this.getToken()
    const headers: Record<string, string> = {}
    if (body !== undefined) headers['Content-Type'] = 'application/json'
    if (token) headers.Authorization = `Bearer ${token}`

    const response = await this.fetchImpl(`${base}${path}`, {
      method,
      headers: Object.keys(headers).length ? headers : undefined,
      body: body === undefined ? undefined : JSON.stringify(body),
    })
    // 401 com token enviado = sessão expirada/inválida (no login não há token).
    if (response.status === 401 && token) this.onUnauthorized()
    if (!response.ok) throw new HttpError(response.status, await this.errorMessage(response))
    if (response.status === 204) return undefined as T
    return (await response.json()) as T
  }

  private async errorMessage(response: Response): Promise<string> {
    try {
      const problem = await response.json()
      return problem.detail ?? problem.title ?? problem.message ?? `Erro ${response.status}`
    } catch {
      // Resposta que não é JSON costuma vir de um proxy/gateway entre o navegador e a API.
      if (response.status === 504 || response.status === 502 || response.status === 503) {
        return `O servidor demorou demais ou ficou indisponível (erro ${response.status}). Aguarde um instante e tente novamente.`
      }
      return `Erro ${response.status}`
    }
  }
}
