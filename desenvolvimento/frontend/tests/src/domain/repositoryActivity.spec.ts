import { describe, expect, it } from 'vitest'
import { activityLevel, daysSince, formatPushDate, mostRecentPush, relativeTime, type RepositoryActivity } from '@/domain/sourceControl/RepositoryActivity'

const NOW = new Date('2026-10-18T12:00:00Z')

const repo = (name: string, at: string | null): RepositoryActivity => ({
  name, url: `https://x/${name}`, branch: '', provider: 'GitHub', status: at ? 'Ok' : 'Empty', message: null, connectionName: 'GH',
  lastPush: at ? { at, author: 'Ana', branch: 'main', message: null, sha: null } : null,
})

describe('relativeTime', () => {
  it.each([
    ['2026-10-18T11:59:40Z', 'agora há pouco'],
    ['2026-10-18T11:59:00Z', 'há 1 minuto'],
    ['2026-10-18T11:30:00Z', 'há 30 minutos'],
    ['2026-10-18T11:00:00Z', 'há 1 hora'],
    ['2026-10-18T06:00:00Z', 'há 6 horas'],
    ['2026-10-17T12:00:00Z', 'há 1 dia'],
    ['2026-10-08T12:00:00Z', 'há 10 dias'],
    ['2026-07-18T12:00:00Z', 'há 3 meses'],
    ['2024-10-18T12:00:00Z', 'há 2 anos'],
  ])('%s → %s', (iso, expected) => expect(relativeTime(iso, NOW)).toBe(expected))

  it('data inválida não gera texto', () => expect(relativeTime('lixo', NOW)).toBe(''))
})

describe('formatPushDate / daysSince', () => {
  it('formata dia, mês, ano, hora e minuto', () => {
    const d = new Date(2026, 9, 7, 9, 5) // horário local
    expect(formatPushDate(d.toISOString())).toBe('07/10/2026 09:05')
    expect(formatPushDate('lixo')).toBe('—')
  })
  it('conta dias inteiros desde o envio', () => {
    expect(daysSince('2026-10-04T12:00:00Z', NOW)).toBe(14)
    expect(daysSince('2026-10-18T13:00:00Z', NOW)).toBe(0)
  })
})

describe('mostRecentPush', () => {
  it('escolhe o envio mais recente, ignorando repositórios sem envio', () => {
    const list = [repo('antigo', '2026-01-01T00:00:00Z'), repo('vazio', null), repo('novo', '2026-10-01T00:00:00Z')]
    expect(mostRecentPush(list)!.name).toBe('novo')
    expect(mostRecentPush([repo('vazio', null)])).toBeNull()
  })
})

describe('activityLevel', () => {
  it.each([
    ['2026-10-18T10:00:00Z', 'active'],
    ['2026-10-12T12:00:00Z', 'active'], // 6 dias
    ['2026-10-11T12:00:00Z', 'attention'], // 7 dias
    ['2026-09-19T12:00:00Z', 'attention'], // 29 dias
    ['2026-09-18T12:00:00Z', 'stale'], // 30 dias
  ])('%s → %s', (iso, level) => expect(activityLevel(iso, NOW)).toBe(level))
})
