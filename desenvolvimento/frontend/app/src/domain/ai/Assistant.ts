import { DomainError } from '../shared/DomainError'
import type { AiProvider } from './AiAccount'
import { L, LF, localized } from '../shared/Localization'

export type AssistantAction = 'CreateSchedule' | 'ReviewSchedule' | 'AnalyzeDelays' | 'ProcessInsights' | 'CorrectiveActions' | 'ExecutiveSummary' | 'Ask' | 'FinancialAnalysis' | 'CostReduction' | 'ProfitMaximization' | 'FinancialScenarios' | 'CodeReview' | 'ArchitectureAnalysis' | 'SecurityReview' | 'TechnicalDebt' | 'RepositoryHealth' | 'DependenciesAnalysis' | 'TestsAndPipeline' | 'TechnicalOnboarding'

export interface AssistantActionInfo {
  id: AssistantAction
  /** Grupo exibido na tela do assistente. */
  group: 'management' | 'financial' | 'technical'
  title: string
  description: string
  icon: string[]
  color: string
  /** O projeto é obrigatório (a IA lê cronograma, impactos e diário dele). */
  project: 'required' | 'optional' | 'none'
  input: 'required' | 'optional'
  inputLabel: string
  inputPlaceholder: string
  runLabel: string
  /** Análise técnica: lê o código dos repositórios do projeto (e permite escolher um deles). */
  repositories?: boolean
}

export const ASSISTANT_ACTIONS: AssistantActionInfo[] = localized([
  {
    id: 'CreateSchedule', group: 'management', title: 'Criar cronograma', description: 'Gera fases, tarefas, durações e dependências a partir do escopo. Você revisa e cria no projeto.',
    icon: ['M3 5h8', 'M7 12h10', 'M13 19h8', 'M3 3v18'], color: '#6e3f75', project: 'none', input: 'required',
    inputLabel: 'Escopo do projeto', inputPlaceholder: 'Descreva o que será construído: objetivos, módulos, integrações, prazos desejados, tamanho da equipe…', runLabel: 'Gerar cronograma',
  },
  {
    id: 'ReviewSchedule', group: 'management', title: 'Revisar cronograma', description: 'Aponta riscos e propõe ajustes no cronograma. Você aprova cada ajuste e ele é aplicado na hora.',
    icon: ['M9 11l3 3 8-8', 'M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11'], color: '#0e7490', project: 'required', input: 'optional',
    inputLabel: 'Foco da revisão (opcional)', inputPlaceholder: 'Ex.: priorize a entrega de 30/11, ou verifique a sobrecarga da equipe…', runLabel: 'Revisar cronograma',
  },
  {
    id: 'AnalyzeDelays', group: 'management', title: 'Analisar atrasos', description: 'Descobre as causas dos atrasos cruzando cronograma, impactos, diário das tarefas e mudanças de prazo.',
    icon: ['M12 8v4l3 2', 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18z'], color: '#e05a2b', project: 'required', input: 'optional',
    inputLabel: 'Foco da análise (opcional)', inputPlaceholder: 'Ex.: priorize a fase de integração, ou compare com o mês passado…', runLabel: 'Analisar atrasos',
  },
  {
    id: 'ProcessInsights', group: 'management', title: 'Insights de melhoria', description: 'Aponta o que melhorar no processo de desenvolvimento, sempre com evidências do histórico do projeto.',
    icon: ['M9 18h6', 'M10 22h4', 'M12 2a7 7 0 0 0-4 12.7c.6.5 1 1.2 1 2V17h6v-.3c0-.8.4-1.5 1-2A7 7 0 0 0 12 2z'], color: '#c9810f', project: 'required', input: 'optional',
    inputLabel: 'Foco (opcional)', inputPlaceholder: 'Ex.: estimativas, qualidade, comunicação com o cliente, dependências…', runLabel: 'Gerar insights',
  },
  {
    id: 'CorrectiveActions', group: 'management', title: 'Ações corretivas', description: 'Propõe um plano de ações com responsável, prazo e indicador de sucesso para recolocar o projeto no rumo.',
    icon: ['M9 11l3 3 8-8', 'M20 12v7a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2h9'], color: '#2e7d5c', project: 'required', input: 'optional',
    inputLabel: 'Restrições (opcional)', inputPlaceholder: 'Ex.: não é possível aumentar a equipe; a entrega de 30/11 é inegociável…', runLabel: 'Propor ações',
  },
  {
    id: 'ExecutiveSummary', group: 'management', title: 'Resumo executivo', description: 'Resume situação, avanços, riscos e decisões necessárias em um texto pronto para stakeholders.',
    icon: ['M4 6h16', 'M4 12h16', 'M4 18h10'], color: '#3f5fae', project: 'required', input: 'optional',
    inputLabel: 'Público (opcional)', inputPlaceholder: 'Ex.: diretoria, cliente final, time técnico…', runLabel: 'Gerar resumo',
  },
  {
    id: 'Ask', group: 'management', title: 'Perguntar', description: 'Faça uma pergunta livre sobre um projeto (ou sobre gestão em geral, sem escolher projeto).',
    icon: ['M21 15a2 2 0 0 1-2 2H8l-5 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z'], color: '#6f6962', project: 'optional', input: 'required',
    inputLabel: 'Sua pergunta', inputPlaceholder: 'Ex.: Qual tarefa mais ameaça a data de entrega? Quem está sobrecarregado?', runLabel: 'Perguntar',
  },
  {
    id: 'FinancialAnalysis', group: 'financial', title: 'Análise financeira', description: 'Avalia orçamento, custo estimado, execução e retorno: aponta se há lucro ou prejuízo previsto, onde está o custo e os riscos financeiros.',
    icon: ['M12 1v22', 'M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6'], color: '#1f8f5f', project: 'required', input: 'optional',
    inputLabel: 'Foco da análise (opcional)', inputPlaceholder: 'Ex.: compare o executado com o avanço, ou foque na fase de desenvolvimento…', runLabel: 'Analisar finanças',
  },
  {
    id: 'CostReduction', group: 'financial', title: 'Reduzir custos', description: 'Encontra oportunidades de economia com a conta mostrada: tarefas caras, alocação de recursos, retrabalho e atrasos.',
    icon: ['M3 7l6 6 4-4 8 8', 'M21 11v6h-6'], color: '#c9302c', project: 'required', input: 'optional',
    inputLabel: 'Restrições (opcional)', inputPlaceholder: 'Ex.: não podemos reduzir escopo; a equipe atual deve ser mantida…', runLabel: 'Buscar economia',
  },
  {
    id: 'ProfitMaximization', group: 'financial', title: 'Maximizar lucro', description: 'Propõe alavancas para aumentar o resultado: reduzir custo, antecipar retorno e evitar perdas, com plano de 30 dias.',
    icon: ['M3 17l6-6 4 4 8-8', 'M15 7h6v6'], color: '#b8860b', project: 'required', input: 'optional',
    inputLabel: 'Objetivo (opcional)', inputPlaceholder: 'Ex.: priorize ganhos rápidos, ou considere que o retorno começa após o go-live…', runLabel: 'Maximizar lucro',
  },
  {
    id: 'FinancialScenarios', group: 'financial', title: 'Cenários e previsão', description: 'Simula cenários (base, atraso, otimizado, orçamento cheio) e mostra o impacto no custo, no lucro e no ROI.',
    icon: ['M4 20V10', 'M10 20V4', 'M16 20v-7', 'M22 20H2'], color: '#3f5fae', project: 'required', input: 'optional',
    inputLabel: 'Cenário a simular (opcional)', inputPlaceholder: 'Ex.: e se o projeto atrasar 3 semanas? e se trocarmos um recurso sênior por pleno?…', runLabel: 'Simular cenários',
  },
  {
    id: 'CodeReview', group: 'technical', title: 'Revisar código', description: 'Code review da amostra de código: bugs, legibilidade, tratamento de erros, desempenho e boas práticas, com `arquivo:linha` e correção sugerida.',
    icon: ['M16 18l6-6-6-6', 'M8 6l-6 6 6 6'], color: '#6e3f75', project: 'required', input: 'optional', repositories: true,
    inputLabel: 'Foco da revisão (opcional)', inputPlaceholder: 'Ex.: priorize tratamento de erros e desempenho das consultas, ou revise só a camada de API…', runLabel: 'Revisar código',
  },
  {
    id: 'ArchitectureAnalysis', group: 'technical', title: 'Analisar arquitetura', description: 'Identifica camadas, módulos, padrões e stack, aponta acoplamento e riscos e propõe uma evolução em etapas.',
    icon: ['M3 3h7v7H3z', 'M14 3h7v7h-7z', 'M14 14h7v7h-7z', 'M3 14h7v7H3z'], color: '#3f5fae', project: 'required', input: 'optional', repositories: true,
    inputLabel: 'Foco (opcional)', inputPlaceholder: 'Ex.: escalabilidade, separação entre domínio e infraestrutura, preparação para microsserviços…', runLabel: 'Analisar arquitetura',
  },
  {
    id: 'SecurityReview', group: 'technical', title: 'Revisar segurança', description: 'Procura falhas de segurança no código (OWASP), segredos expostos e dependências vulneráveis, e monta um plano de correção.',
    icon: ['M12 3l8 3v6c0 4.5-3.2 8.2-8 9-4.8-.8-8-4.5-8-9V6z', 'M12 8v5', 'M12 16.5v.01'], color: '#a61e1e', project: 'required', input: 'optional', repositories: true,
    inputLabel: 'Foco (opcional)', inputPlaceholder: 'Ex.: autenticação e autorização, upload de arquivos, injeção de SQL, configuração de CORS…', runLabel: 'Revisar segurança',
  },
  {
    id: 'TechnicalDebt', group: 'technical', title: 'Dívida técnica', description: 'Mapeia hotspots, duplicação, arquivos grandes e falta de testes, estima o esforço e prioriza o que pagar primeiro.',
    icon: ['M3 17l6-6 4 4 8-8', 'M17 7h4v4'], color: '#c9810f', project: 'required', input: 'optional', repositories: true,
    inputLabel: 'Foco (opcional)', inputPlaceholder: 'Ex.: o que atrapalha a entrega de novas funcionalidades? quais módulos refatorar primeiro?…', runLabel: 'Avaliar dívida técnica',
  },
  {
    id: 'RepositoryHealth', group: 'technical', title: 'Saúde do repositório', description: 'Nota e semáforo com atividade de commits, concentração de autoria, documentação, licença, CI, testes e alertas de segurança.',
    icon: ['M22 12h-4l-3 9L9 3l-3 9H2'], color: '#1f8f5f', project: 'required', input: 'optional', repositories: true,
    inputLabel: 'Foco (opcional)', inputPlaceholder: 'Ex.: compare os repositórios entre si, ou avalie o risco de depender de poucas pessoas…', runLabel: 'Avaliar saúde',
  },
  {
    id: 'DependenciesAnalysis', group: 'technical', title: 'Dependências e stack', description: 'Lê manifestos e contêineres, resume a stack, aponta riscos de versões e licenças e sugere um plano de atualização.',
    icon: ['M21 16V8a2 2 0 0 0-1-1.7l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.7l7 4a2 2 0 0 0 2 0l7-4a2 2 0 0 0 1-1.7z', 'M3.3 7L12 12l8.7-5', 'M12 22V12'], color: '#0e7490', project: 'required', input: 'optional', repositories: true,
    inputLabel: 'Foco (opcional)', inputPlaceholder: 'Ex.: o que atualizar primeiro? há risco com a versão do runtime?…', runLabel: 'Analisar dependências',
  },
  {
    id: 'TestsAndPipeline', group: 'technical', title: 'Testes e pipeline', description: 'Avalia a pirâmide de testes, a qualidade dos testes lidos e o pipeline de CI/CD, com um plano de melhoria.',
    icon: ['M9 11l3 3 8-8', 'M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11'], color: '#2e7d5c', project: 'required', input: 'optional', repositories: true,
    inputLabel: 'Foco (opcional)', inputPlaceholder: 'Ex.: como começar a ter testes automatizados? o pipeline faz varredura de segurança?…', runLabel: 'Avaliar testes e CI/CD',
  },
  {
    id: 'TechnicalOnboarding', group: 'technical', title: 'Guia de onboarding', description: 'Gera um guia para novos desenvolvedores: arquitetura, estrutura de pastas, como rodar e por onde começar.',
    icon: ['M4 19.5A2.5 2.5 0 0 1 6.5 17H20', 'M6.5 2H20v20H6.5A2.5 2.5 0 0 1 4 19.5v-15A2.5 2.5 0 0 1 6.5 2z'], color: '#e05a2b', project: 'required', input: 'optional', repositories: true,
    inputLabel: 'Perfil de quem vai ler (opcional)', inputPlaceholder: 'Ex.: desenvolvedor pleno que não conhece .NET, ou analista de QA…', runLabel: 'Gerar guia',
  },
])

export const ACTION_GROUPS = localized([
  { id: 'management' as const, title: 'Gestão do projeto' },
  { id: 'financial' as const, title: 'Financeiro' },
  { id: 'technical' as const, title: 'Análise técnica dos repositórios' },
])

export const actionInfo = (id: AssistantAction): AssistantActionInfo => ASSISTANT_ACTIONS.find((a) => a.id === id)!

export interface SchedulePlanTask {
  name: string
  durationDays: number
  /** 0 = fase, 1 = tarefa, 2 = subtarefa. */
  level: number
  resources: string | null
  /** Posições (1, 2…) de tarefas anteriores da lista. */
  dependsOn: number[] | null
  notes: string | null
}

export interface SchedulePlan {
  tasks: SchedulePlanTask[]
  summary: string | null
  assumptions: string[] | null
}

export interface AssistantRunInput {
  accountId: string
  model: string | null
  action: AssistantAction
  projectId: string | null
  input: string | null
  /** Análises técnicas: o repositório do projeto a analisar; nulo analisa todos. */
  repositoryUrl?: string | null
}

export type ReviewSeverity = 'Low' | 'Medium' | 'High'
export type AdjustmentType = 'ChangeDuration' | 'ChangeStart' | 'AssignResource' | 'AddDependency' | 'RemoveDependency' | 'AddTask'

export const ADJUSTMENT_LABELS: Record<AdjustmentType, string> = localized({
  ChangeDuration: 'Duração', ChangeStart: 'Início', AssignResource: 'Responsável', AddDependency: 'Nova dependência', RemoveDependency: 'Remover dependência', AddTask: 'Nova tarefa',
})
export const SEVERITY_LABELS: Record<ReviewSeverity, string> = localized({ Low: 'Baixo', Medium: 'Médio', High: 'Alto' })
export const SEVERITY_COLORS: Record<ReviewSeverity, string> = { Low: '#2e9e6b', Medium: '#e8a013', High: '#c9302c' }

export interface ScheduleRisk {
  title: string
  severity: ReviewSeverity
  description: string
  evidence: string | null
  rows: number[]
}

/** Ajuste proposto pela IA, já resolvido contra o cronograma real; só é aplicado depois da aprovação. */
export interface ScheduleAdjustment {
  id: string
  type: AdjustmentType
  title: string
  rationale: string
  taskId: string | null
  taskRow: number | null
  taskName: string | null
  durationDays: number | null
  start: string | null
  resources: string | null
  predecessorId: string | null
  predecessorRow: number | null
  predecessorName: string | null
  lagDays: number | null
  newTaskName: string | null
  newTaskNotes: string | null
  currentText: string
  proposedText: string
  expectedCurrent: string
}

export interface ScheduleReview {
  summary: string
  risks: ScheduleRisk[]
  adjustments: ScheduleAdjustment[]
  discarded: number
}

export interface ApplyAdjustmentResult {
  message: string
  projectFinishBefore: string | null
  projectFinishAfter: string | null
  taskFinishBefore: string | null
  taskFinishAfter: string | null
}

/** Situação de cada ajuste na tela de revisão. */
export type DecisionStatus = 'pending' | 'applying' | 'applied' | 'rejected' | 'failed'
export interface Decision {
  status: DecisionStatus
  result?: ApplyAdjustmentResult
  error?: string
}

/** Dias (positivo = atrasa) entre duas datas AAAA-MM-DD; nulo se faltar alguma. */
export function shiftDays(before: string | null, after: string | null): number | null {
  if (!before || !after) return null
  return Math.round((Date.parse(after) - Date.parse(before)) / 86_400_000)
}

export function reviewProgress(review: ScheduleReview, decisions: Record<string, Decision>) {
  const all = review.adjustments.map((a) => decisions[a.id]?.status ?? 'pending')
  return { total: all.length, applied: all.filter((s) => s === 'applied').length, rejected: all.filter((s) => s === 'rejected').length, pending: all.filter((s) => s === 'pending' || s === 'failed' || s === 'applying').length }
}

export interface AssistantResult {
  action: AssistantAction
  content: string
  plan: SchedulePlan | null
  provider: AiProvider
  model: string
  durationMs: number
  contextTruncated: boolean
  warning: string | null
  review: ScheduleReview | null
  /** Análises técnicas: o que foi lido de cada repositório e enviado ao modelo. */
  repositories?: RepositoryContextInfo[] | null
}

export interface RepositoryContextInfo {
  name: string
  url: string
  branch: string | null
  status: 'Ok' | 'NoConnection' | 'Error'
  message: string | null
  filesInRepository: number
  treeTruncated: boolean
  /** Caminhos dos arquivos cujo conteúdo foi enviado ao modelo. */
  filesSent: string[]
  secretsHidden: number
}

export const MAX_ASSISTANT_INPUT = 20000

/** Confere os dados antes de gastar uma chamada ao modelo. */
export function validateAssistantRun(input: AssistantRunInput): AssistantRunInput {
  const info = actionInfo(input.action)
  const text = (input.input ?? '').trim()
  if (!input.accountId) throw new DomainError(L('Escolha a conta de IA.'))
  if (!(input.model ?? '').trim()) throw new DomainError(L('Escolha o modelo.'))
  if (info.project === 'required' && !input.projectId) throw new DomainError(L('Escolha o projeto.'))
  if (info.input === 'required' && !text) throw new DomainError(LF('Preencha: {campo}.', { campo: info.inputLabel.toLowerCase() }))
  if (input.action === 'CreateSchedule' && text.length < 20) throw new DomainError(L('Descreva o escopo com mais detalhes (algumas frases) para gerar um bom cronograma.'))
  if (text.length > MAX_ASSISTANT_INPUT) throw new DomainError(LF('O texto deve ter no máximo {MAX_ASSISTANT_INPUT} caracteres.', { MAX_ASSISTANT_INPUT }))
  return {
    ...input, input: text || null, model: input.model!.trim(), projectId: info.project === 'none' ? null : input.projectId,
    repositoryUrl: info.repositories ? (input.repositoryUrl ?? '').trim() || null : null,
  }
}

/** Resumo da proposta de cronograma: contagem de fases/tarefas e esforço somado. */
export function planTotals(plan: SchedulePlan): { phases: number; tasks: number; effortDays: number; dependencies: number } {
  return {
    phases: plan.tasks.filter((t) => t.level === 0).length,
    tasks: plan.tasks.filter((t) => t.level > 0).length,
    effortDays: plan.tasks.reduce((s, t) => s + t.durationDays, 0),
    dependencies: plan.tasks.reduce((s, t) => s + (t.dependsOn?.length ?? 0), 0),
  }
}

export interface ApplyPlanResult {
  created: number
  dependencies: number
}
