import { describe, expect, it, vi } from 'vitest'
import { HttpCustomerRepository } from '@/infrastructure/customers/HttpCustomerRepository'
import { FetchHttpClient, HttpError } from '@/infrastructure/http/HttpClient'

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

describe('FetchHttpClient', () => {
  it('envia JSON e devolve o corpo', async () => {
    const f = vi.fn().mockResolvedValue(json({ ok: true }))
    const client = new FetchHttpClient('http://h', f)
    expect(await client.request('POST', '/x', { a: 1 })).toEqual({ ok: true })
    expect(f).toHaveBeenCalledWith('http://h/x', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: '{"a":1}',
    })
  })

  it('envia o token Bearer e avisa quando a sessão é rejeitada', async () => {
    const f = vi.fn().mockResolvedValue(json({ title: 'Não autorizado' }, 401))
    const onUnauthorized = vi.fn()
    const client = new FetchHttpClient('', f, () => 'tok', onUnauthorized)
    await expect(client.request('GET', '/x')).rejects.toMatchObject({ status: 401 })
    expect(f.mock.calls[0][1].headers).toEqual({ Authorization: 'Bearer tok' })
    expect(onUnauthorized).toHaveBeenCalledOnce()
  })

  it('não dispara onUnauthorized em rota anônima sem token (ex.: login inválido)', async () => {
    const onUnauthorized = vi.fn()
    const client = new FetchHttpClient('', vi.fn().mockResolvedValue(json({ detail: 'Login ou senha inválidos.' }, 401)), () => null, onUnauthorized)
    await expect(client.request('POST', '/api/auth/login', {})).rejects.toThrow('Login ou senha inválidos.')
    expect(onUnauthorized).not.toHaveBeenCalled()
  })

  it('sessão expirada (token já descartado) em rota protegida volta ao login em vez de mostrar só o erro 401', async () => {
    const onUnauthorized = vi.fn()
    const client = new FetchHttpClient('', vi.fn().mockResolvedValue(json({ title: 'Não autorizado' }, 401)), () => null, onUnauthorized)
    await expect(client.request('POST', '/api/projects/p/schedule/tasks/t/checklist', { title: 'x', status: 'Todo' })).rejects.toMatchObject({ status: 401 })
    expect(onUnauthorized).toHaveBeenCalledOnce()
    await expect(client.upload('/api/projects/p/schedule/tasks/t/attachments', new FormData())).rejects.toMatchObject({ status: 401 })
    await expect(client.download('/api/projects/p/attachments/a/content')).rejects.toMatchObject({ status: 401 })
    expect(onUnauthorized).toHaveBeenCalledTimes(3)
  })

  it('retorna undefined em 204', async () => {
    const client = new FetchHttpClient('', vi.fn().mockResolvedValue(new Response(null, { status: 204 })))
    expect(await client.request('DELETE', '/x')).toBeUndefined()
  })

  it('lança HttpError com a mensagem da API', async () => {
    const client = new FetchHttpClient('', vi.fn().mockResolvedValue(json({ detail: 'E-mail inválido.' }, 400)))
    await expect(client.request('POST', '/x', {})).rejects.toMatchObject({
      status: 400,
      message: 'E-mail inválido.',
    })
  })

  it('usa mensagem genérica quando a resposta não é JSON', async () => {
    const client = new FetchHttpClient('', vi.fn().mockResolvedValue(new Response('boom', { status: 500 })))
    await expect(client.request('GET', '/x')).rejects.toBeInstanceOf(HttpError)
  })

  it('explica o 504/502/503 de um proxy (resposta que não é JSON)', async () => {
    for (const status of [502, 503, 504]) {
      const client = new FetchHttpClient('', vi.fn().mockResolvedValue(new Response('<html>Gateway Time-out</html>', { status })))
      await expect(client.request('POST', '/api/ai/assistant/run')).rejects.toMatchObject({ status, message: expect.stringContaining(`erro ${status}`) })
    }
  })
})

describe('HttpCustomerRepository', () => {
  const dto = { id: '1', name: 'Ana', email: 'ana@x.com', createdAt: '2025-01-01T00:00:00Z' }

  it('mapeia DTOs para entidades de domínio', async () => {
    const http = { request: vi.fn().mockResolvedValue([dto]) }
    const [c] = await new HttpCustomerRepository(http).list()
    expect(http.request).toHaveBeenCalledWith('GET', '/api/customers')
    expect(c.email.value).toBe('ana@x.com')
    expect(c.createdAt).toBeInstanceOf(Date)
  })

  it('usa os verbos e rotas corretos', async () => {
    const http = { request: vi.fn().mockResolvedValue(dto) }
    const repo = new HttpCustomerRepository(http)
    await repo.get('1')
    await repo.create({ name: 'Ana', email: 'ana@x.com' })
    await repo.update('1', { name: 'Ana', email: 'ana@x.com' })
    await repo.remove('1')
    expect(http.request.mock.calls.map((c) => [c[0], c[1]])).toEqual([
      ['GET', '/api/customers/1'],
      ['POST', '/api/customers'],
      ['PUT', '/api/customers/1'],
      ['DELETE', '/api/customers/1'],
    ])
  })
})
