import { describe, expect, it } from 'vitest'
import { DomainError } from '@/domain/shared/DomainError'
import { scmProviderInfo, validateScmConnection, type ScmConnection, type ScmConnectionInput } from '@/domain/sourceControl/ScmConnection'

const input = (over: Partial<ScmConnectionInput> = {}): ScmConnectionInput => ({
  name: 'GitHub da empresa', provider: 'GitHub', baseUrl: null, username: null, organization: null, token: 'ghp_abcd1234', active: true, ...over,
})

const saved = (over: Partial<ScmConnection> = {}): ScmConnection => ({
  id: '1', name: 'GitHub', provider: 'GitHub', baseUrl: null, username: null, organization: null, hasToken: true, tokenHint: '…1234', active: true, updatedAt: '2026-10-18T00:00:00Z', ...over,
})

describe('validateScmConnection', () => {
  it('aceita uma conexão mínima e normaliza os campos', () => {
    const v = validateScmConnection(input({ name: '  GitHub  ', baseUrl: ' ', organization: '', token: ' tok ' }), null)
    expect(v).toMatchObject({ name: 'GitHub', baseUrl: null, organization: null, token: 'tok' })
  })

  it('exige nome e limita o tamanho', () => {
    expect(() => validateScmConnection(input({ name: ' ' }), null)).toThrow(DomainError)
    expect(() => validateScmConnection(input({ name: 'x'.repeat(101) }), null)).toThrow('no máximo 100')
  })

  it('exige token na criação e permite deixá-lo em branco ao editar o mesmo serviço', () => {
    expect(() => validateScmConnection(input({ token: '' }), null)).toThrow('token')
    expect(validateScmConnection(input({ token: '' }), saved()).token).toBeNull()
    expect(() => validateScmConnection(input({ provider: 'GitLab', token: '' }), saved())).toThrow('token')
  })

  it('exige endereço válido em servidores próprios', () => {
    expect(() => validateScmConnection(input({ provider: 'Gitea' }), null)).toThrow('endereço do servidor')
    expect(() => validateScmConnection(input({ provider: 'Gitea', baseUrl: 'git.x.com' }), null)).toThrow('http://')
    expect(validateScmConnection(input({ provider: 'Gitea', baseUrl: 'https://git.x.com' }), null).baseUrl).toBe('https://git.x.com')
  })

  it('exige usuário no Bitbucket e organização no Azure DevOps', () => {
    expect(() => validateScmConnection(input({ provider: 'Bitbucket' }), null)).toThrow('usuário')
    expect(() => validateScmConnection(input({ provider: 'AzureDevOps' }), null)).toThrow('organização')
    expect(validateScmConnection(input({ provider: 'AzureDevOps', organization: 'acme' }), null).organization).toBe('acme')
  })

  it('descreve cada serviço', () => {
    expect(scmProviderInfo('Bitbucket').needsUsername).toBe(true)
    expect(scmProviderInfo('Other').needsUrl).toBe(true)
  })
})
