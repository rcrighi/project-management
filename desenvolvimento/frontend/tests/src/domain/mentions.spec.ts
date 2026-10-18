import { describe, expect, it } from 'vitest'
import { activeMention, applyMention, splitMentions, suggestUsers, type MentionableUser } from '@/domain/mentions/Mention'

const users: MentionableUser[] = [
  { login: 'ana', name: 'Ana Souza' },
  { login: 'joao.silva', name: 'João Silva' },
  { login: 'marina', name: 'Marina Alves' },
]

describe('activeMention', () => {
  it('detecta o @ sendo digitado antes do cursor', () => {
    expect(activeMention('Oi @an', 6)).toEqual({ start: 3, query: 'an' })
    expect(activeMention('@', 1)).toEqual({ start: 0, query: '' })
    expect(activeMention('linha\n@jo', 9)).toEqual({ start: 6, query: 'jo' })
  })
  it('ignora e-mails, texto sem @ e menção já seguida de espaço', () => {
    expect(activeMention('fulano@empresa', 14)).toBeNull()
    expect(activeMention('sem arroba', 10)).toBeNull()
    expect(activeMention('@ana e', 6)).toBeNull()
  })
  it('usa a posição do cursor, não o fim do texto', () => {
    expect(activeMention('@an depois', 3)).toEqual({ start: 0, query: 'an' })
  })
})

describe('suggestUsers', () => {
  it('sem consulta lista os primeiros, respeitando o limite', () => {
    expect(suggestUsers(users, '', 2).map((u) => u.login)).toEqual(['ana', 'joao.silva'])
  })
  it('filtra por login ou nome, sem diferenciar maiúsculas, começando pelos que iniciam com a consulta', () => {
    expect(suggestUsers(users, 'SIL').map((u) => u.login)).toEqual(['joao.silva'])
    expect(suggestUsers(users, 'a').map((u) => u.login)).toEqual(['ana', 'joao.silva', 'marina'])
    expect(suggestUsers(users, 'alv').map((u) => u.login)).toEqual(['marina'])
    expect(suggestUsers([{ login: 'bia', name: 'Bia' }, { login: 'ana', name: 'Ana' }], 'a').map((u) => u.login)).toEqual(['ana', 'bia'])
    expect(suggestUsers(users, 'zzz')).toEqual([])
  })
})

describe('applyMention', () => {
  it('troca o trecho digitado pelo login e posiciona o cursor depois do espaço', () => {
    const r = applyMention('Oi @an tudo', { start: 3, query: 'an' }, 6, 'ana')
    expect(r.text).toBe('Oi @ana  tudo')
    expect(r.caret).toBe(8)
  })
})

describe('splitMentions', () => {
  it('destaca só menções a usuários conhecidos', () => {
    expect(splitMentions('Ver com @ana e @fantasma.', users)).toEqual([
      { text: 'Ver com ' }, { text: '@ana', login: 'ana' }, { text: ' e @fantasma.' },
    ])
  })
  it('não confunde pontuação final nem e-mail', () => {
    expect(splitMentions('@joao.silva.', users)).toEqual([{ text: '@joao.silva', login: 'joao.silva' }, { text: '.' }])
    expect(splitMentions('ana@x.com', users)).toEqual([{ text: 'ana@x.com' }])
  })
  it('sem menções devolve o texto inteiro', () => {
    expect(splitMentions('nada', users)).toEqual([{ text: 'nada' }])
    expect(splitMentions('', users)).toEqual([])
  })
})
