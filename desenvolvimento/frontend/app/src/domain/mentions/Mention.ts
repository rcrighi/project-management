/** User: usuário do sistema (recebe o aviso no sino). Member: signatário de grupo de notificação (recebe por e-mail). */
export type MentionTarget = 'User' | 'Member'

/** Quem pode ser mencionado com @login (para signatário de grupo, o login é a parte do e-mail antes do @). */
export interface MentionableUser {
  login: string
  name: string
  kind?: MentionTarget
}

/** Aviso dentro do sistema (hoje: alguém mencionou o usuário no diário de uma tarefa). */
export interface UserNotification {
  id: string
  projectId: string
  taskId: string
  commentId: string
  actor: string
  taskName: string
  message: string
  createdAt: string
  read: boolean
}

export interface UserNotifications {
  items: UserNotification[]
  unread: number
}

/** Menção em digitação: posição do "@" e o que já foi escrito depois dele. */
export interface MentionDraft {
  start: number
  query: string
}

const DRAFT = /(?:^|[^\w@.\-])@([\w.\-]*)$/

/** Há uma menção sendo digitada logo antes do cursor? */
export function activeMention(text: string, caret: number): MentionDraft | null {
  const m = DRAFT.exec(text.slice(0, caret))
  return m ? { start: caret - m[1]!.length - 1, query: m[1]! } : null
}

/** Sugestões para o que foi digitado: começa com a consulta (login ou nome) primeiro, depois quem a contém. */
export function suggestUsers(users: MentionableUser[], query: string, limit = 6): MentionableUser[] {
  const q = query.trim().toLowerCase()
  if (!q) return users.slice(0, limit)
  const rank = (u: MentionableUser) => {
    const login = u.login.toLowerCase()
    const name = u.name.toLowerCase()
    if (login.startsWith(q) || name.startsWith(q)) return 0
    if (login.includes(q) || name.split(/\s+/).some((w) => w.startsWith(q)) || name.includes(q)) return 1
    return -1
  }
  return users.map((u) => ({ u, r: rank(u) })).filter((x) => x.r >= 0).sort((a, b) => a.r - b.r).slice(0, limit).map((x) => x.u)
}

/** Troca o "@consulta" pelo "@login " escolhido e devolve o novo texto e a nova posição do cursor. */
export function applyMention(text: string, draft: MentionDraft, caret: number, login: string): { text: string; caret: number } {
  const inserted = `@${login} `
  return { text: text.slice(0, draft.start) + inserted + text.slice(caret), caret: draft.start + inserted.length }
}

export interface MentionSegment {
  text: string
  /** Login do usuário, quando o trecho é uma menção válida. */
  login?: string
}

const TOKEN = /(?<![\w@.\-])@([\w.\-]+)/g

/** Divide o texto em trechos comuns e menções a usuários conhecidos (para destacar na tela). */
export function splitMentions(text: string, users: MentionableUser[]): MentionSegment[] {
  const known = new Set(users.map((u) => u.login.toLowerCase()))
  const segments: MentionSegment[] = []
  let last = 0
  for (const m of text.matchAll(TOKEN)) {
    let candidate = m[1]!.toLowerCase()
    // "@ana." no fim de frase: a pontuação final não faz parte do login.
    while (candidate && !known.has(candidate)) candidate = candidate.slice(0, -1).replace(/[.\-_]+$/, '')
    if (!candidate) continue
    const start = m.index!
    if (start > last) segments.push({ text: text.slice(last, start) })
    segments.push({ text: text.slice(start, start + 1 + candidate.length), login: candidate })
    last = start + 1 + candidate.length
  }
  if (last < text.length) segments.push({ text: text.slice(last) })
  return segments
}
