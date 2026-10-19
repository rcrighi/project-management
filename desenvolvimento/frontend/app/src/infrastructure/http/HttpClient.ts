import { L, LF } from '../../domain/shared/Localization'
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

/** Envio e recebimento de arquivos (multipart e blob), à parte das chamadas JSON. */
export interface FileTransferClient {
  upload<T>(path: string, form: FormData): Promise<T>
  download(path: string): Promise<Blob>
}

type Fetch = typeof fetch

export class FetchHttpClient implements HttpClient, FileTransferClient {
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
    if (this.sessionRejected(response, path, token)) this.onUnauthorized()
    if (!response.ok) throw new HttpError(response.status, await this.errorMessage(response))
    if (response.status === 204) return undefined as T
    return (await response.json()) as T
  }

  /** POST multipart: o navegador define o Content-Type (com o boundary), por isso só vai o token. */
  async upload<T>(path: string, form: FormData): Promise<T> {
    const response = await this.send('POST', path, form)
    return (await response.json()) as T
  }

  async download(path: string): Promise<Blob> {
    return (await this.send('GET', path)).blob()
  }

  private async send(method: string, path: string, body?: FormData): Promise<Response> {
    const base = typeof this.baseUrl === 'function' ? this.baseUrl() : this.baseUrl
    const token = this.getToken()
    const response = await this.fetchImpl(`${base}${path}`, { method, headers: token ? { Authorization: `Bearer ${token}` } : undefined, body })
    if (this.sessionRejected(response, path, token)) this.onUnauthorized()
    if (!response.ok) throw new HttpError(response.status, await this.errorMessage(response))
    return response
  }

  /**
   * 401 numa rota protegida = sessão expirada/inválida. Vale também sem token: o token expirado é descartado antes do
   * envio, e sem isso a tela ficaria só com "Erro 401". Nas rotas anônimas (login/SSO e configurações públicas) o 401 é
   * credencial inválida e a mensagem da API deve aparecer.
   */
  private sessionRejected(response: Response, path: string, token: string | null): boolean {
    if (response.status !== 401) return false
    return !!token || !(path.startsWith('/api/auth/') || path.endsWith('/public'))
  }

  private async errorMessage(response: Response): Promise<string> {
    try {
      const problem = await response.json()
      return problem.detail ?? problem.title ?? problem.message ?? `Erro ${response.status}`
    } catch {
      // Resposta que não é JSON costuma vir de um proxy/gateway entre o navegador e a API.
      if (response.status === 504 || response.status === 502 || response.status === 503) {
        return LF('O servidor demorou demais ou ficou indisponível (erro {status}). Aguarde um instante e tente novamente.', { status: response.status })
      }
      if (response.status === 413) return L('O arquivo é maior do que o servidor aceita.')
      return `Erro ${response.status}`
    }
  }
}
