import { computed, ref } from 'vue'
import { EMPTY_COST, type ProjectCost } from '@/domain/resources/Resource'
import { EMPTY_EXPENSES, NO_FILTER, filterExpenses, sumExpenses, type Expense, type ExpenseFilter, type ExpenseInput, type ExpensesData } from '@/domain/expenses/Expense'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type Deps = Pick<Container, 'listExpenses' | 'saveExpense' | 'deleteExpense' | 'getProjectCost'>

export function useExpenses(deps: Deps, projectId: string) {
  const data = ref<ExpensesData>(EMPTY_EXPENSES)
  /** Custo do projeto (mão de obra + outros) para situar os custos adicionais no total. */
  const cost = ref<ProjectCost>(EMPTY_COST)
  const filter = ref<ExpenseFilter>({ ...NO_FILTER })
  const loading = ref(true)
  const saving = ref(false)
  const error = ref('')

  const items = computed(() => data.value.items)
  const visible = computed(() => filterExpenses(items.value, filter.value))
  const visibleTotal = computed(() => sumExpenses(visible.value))
  const filtered = computed(() => visible.value.length !== items.value.length)

  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)

  async function loadCost() {
    try {
      const c = await deps.getProjectCost.execute(projectId)
      cost.value = typeof c?.totalCost === 'number' ? c : EMPTY_COST
    } catch { /* informativo */ }
  }

  async function load() {
    loading.value = true
    error.value = ''
    try {
      data.value = await deps.listExpenses.execute(projectId)
      void loadCost()
    } catch (e) {
      error.value = message(e, tl('Não foi possível carregar os custos.'))
    } finally {
      loading.value = false
    }
  }

  /** Devolve `true` quando salvou; em erro mantém o formulário aberto com a mensagem. */
  async function save(id: string | null, input: ExpenseInput): Promise<boolean> {
    saving.value = true
    error.value = ''
    try {
      await deps.saveExpense.execute(projectId, id, input)
      data.value = await deps.listExpenses.execute(projectId)
      void loadCost()
      return true
    } catch (e) {
      error.value = message(e, tl('Não foi possível salvar o custo.'))
      return false
    } finally {
      saving.value = false
    }
  }

  async function remove(expense: Expense): Promise<boolean> {
    saving.value = true
    error.value = ''
    try {
      await deps.deleteExpense.execute(projectId, expense.id)
      data.value = await deps.listExpenses.execute(projectId)
      void loadCost()
      return true
    } catch (e) {
      error.value = message(e, tl('Não foi possível excluir o custo.'))
      return false
    } finally {
      saving.value = false
    }
  }

  /** Alterna entre previsto e realizado sem abrir o formulário. */
  const toggleStatus = (e: Expense) => save(e.id, { ...e, status: e.status === 'Incurred' ? 'Planned' : 'Incurred' })

  return { data, cost, filter, loading, saving, error, items, visible, visibleTotal, filtered, load, save, remove, toggleStatus }
}
