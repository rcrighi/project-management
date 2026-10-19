<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, nextTick, reactive, ref, watch } from 'vue'
import type { CodeRepository, Project, ProjectGroup, ProjectInput, ProjectStatus, ProjectType } from '@/domain/projects/Project'
import { PROJECT_STATUS_LABELS, PROJECT_TYPE_LABELS, REPOSITORY_PROVIDER_LABELS } from '@/domain/projects/Project'
import { groupOptions, repositoryProvider, validateRepositories } from '@/domain/projects/ProjectRules'
import { parseMoney } from '@/domain/resources/Resource'
import { DomainError } from '@/domain/shared/DomainError'
import { todayISO } from '@/domain/schedules/dates'
import type { ProjectTemplate } from '@/domain/templates/Template'
import { templateContents } from '@/domain/templates/TemplateRules'
import FormField from './FormField.vue'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; project: Project | null; groups: ProjectGroup[]; defaultGroupId: string | null; template?: ProjectTemplate | null; error?: string; saving?: boolean }>()
/** `startDate` só vem quando o projeto é criado a partir de um modelo. */
const emit = defineEmits<{ close: []; save: [input: ProjectInput, startDate?: string] }>()
const startDate = ref(todayISO())

const form = reactive<{ name: string; type: ProjectType; version: string; status: ProjectStatus; groupId: string; planned: string; returned: string }>({
  name: '', type: 'Web', version: '', status: 'Planned', groupId: '', planned: '', returned: '',
})
const repos = ref<CodeRepository[]>([])
const draft = reactive({ url: '', name: '', branch: '' })
const repoError = ref('')
const resetDraft = () => { draft.url = ''; draft.name = ''; draft.branch = ''; repoError.value = '' }

/** Valida o rascunho junto da lista; devolve a lista nova ou nulo (com o motivo em `repoError`). */
function tryAdd(): boolean {
  if (!draft.url.trim() && !draft.name.trim() && !draft.branch.trim()) return true
  try {
    repos.value = validateRepositories([...repos.value, { url: draft.url, name: draft.name, branch: draft.branch }])
    resetDraft()
    return true
  } catch (e) {
    repoError.value = e instanceof DomainError ? e.message : tl('Não foi possível adicionar o repositório.')
    return false
  }
}
const removeRepo = (i: number) => { repos.value = repos.value.filter((_, idx) => idx !== i) }

const TYPE_ICONS: Record<ProjectType, string> = {
  Web: 'M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20z|M2 12h20|M12 2a15 15 0 0 1 0 20 15 15 0 0 1 0-20z',
  Api: 'M8 9l-4 3 4 3|M16 9l4 3-4 3|M13.5 6l-3 12',
  Mobile: 'M7 2h10a2 2 0 0 1 2 2v16a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2z|M11 18h2',
  Desktop: 'M3 4h18a1 1 0 0 1 1 1v11a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1z|M8 21h8|M12 17v4',
  Integration: 'M7 7h4v4H7z|M13 13h4v4h-4z|M11 9h2a2 2 0 0 1 2 2v2',
  Other: 'M12 5v14|M5 12h14',
}
const STATUS_COLORS: Record<ProjectStatus, string> = { Planned: '#8a6d1d', InProgress: '#1f6fb2', Completed: '#2f7d4f', OnHold: '#a34a3b' }
const nameInput = ref<HTMLInputElement>()

/** Retorno sobre o investimento, só quando os dois valores estão preenchidos e válidos. */
const roi = computed(() => {
  try {
    const planned = form.planned.trim() ? parseMoney(form.planned) : 0
    const back = form.returned.trim() ? parseMoney(form.returned) : 0
    if (planned <= 0 || back <= 0) return null
    return Math.round(((back - planned) / planned) * 100)
  } catch { return null }
})

const money = (v: number | undefined) => (v ? v.toFixed(2).replace('.', ',') : '')

watch(() => props.open, (open) => {
  if (!open) return
  const p = props.project
  const t = p ? null : (props.template ?? null)
  startDate.value = todayISO()
  Object.assign(form, {
    name: p?.name ?? '', type: p?.type ?? t?.type ?? 'Web', version: p?.version ?? t?.version ?? '', status: p?.status ?? 'Planned',
    groupId: p ? (p.groupId ?? '') : (props.defaultGroupId ?? ''),
    planned: money(p?.plannedValue ?? t?.plannedValue), returned: money(p?.returnValue ?? t?.returnValue),
  })
  repos.value = (p?.repositories ?? []).map((r) => ({ ...r }))
  resetDraft()
  void nextTick(() => nameInput.value?.focus())
})

const fromTemplate = computed(() => !props.project && !!props.template)

const submit = () => {
  if (!tryAdd()) return
  emit('save', { name: form.name, type: form.type, version: form.version, status: form.status, groupId: form.groupId || null, plannedValue: form.planned.trim() ? parseMoney(form.planned) : 0, returnValue: form.returned.trim() ? parseMoney(form.returned) : 0, repositories: repos.value },
    fromTemplate.value ? startDate.value : undefined)
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="proj-backdrop" data-test="project-modal" @click.self="emit('close')">
      <form class="proj" role="dialog" aria-modal="true" :aria-label="project ? tl('Editar projeto') : tl('Novo projeto')" novalidate @submit.prevent="submit" @keydown.esc="emit('close')">
        <header class="proj-hero">
          <span class="proj-hero-glow" aria-hidden="true" />
          <span class="proj-badge">
            <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M10 10.5 8 13l2 2.5" /><path d="m14 10.5 2 2.5-2 2.5" /><path d="M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z" /></svg>
          </span>
          <span class="proj-heading">
            <span class="proj-title">{{ project ? tl('Editar projeto') : tl('Novo projeto') }}</span>
            <span class="proj-subtitle">{{ fromTemplate ? tr('projectModal.baseadoNoModeloN', { n: template!.name }) : tl('Informe os dados do projeto de sistemas.') }}</span>
          </span>
          <button type="button" class="proj-x" :aria-label="tr('common.fechar')" @click="emit('close')">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
          </button>
        </header>

        <div class="proj-body">
          <div v-if="fromTemplate" class="proj-tpl" data-test="project-template-info">
            <div class="proj-tpl-row">
              <div class="proj-tpl-chips">
                <span v-for="c in templateContents(template!)" :key="c.key" class="proj-tpl-chip">{{ c.label }}</span>
                <span v-if="!templateContents(template!).length" class="proj-tpl-chip">{{ tr('projectModal.soOCadastro') }}</span>
              </div>
              <FormField v-if="templateContents(template!).length" :label="tr('projectModal.inicioDoProjeto')">
                <input v-model="startDate" data-test="project-start-date" class="app-field-input proj-tpl-date" type="date" />
              </FormField>
            </div>
            <small>{{ tr('projectModal.asDatasDoCronogramaE') }}</small>
          </div>

          <section class="card">
            <h3 class="card-title"><span class="card-num">1</span>{{ tr('projectModal.identificacao') }}</h3>
            <FormField :label="tr('projectModal.nomeDoProjeto')" required>
              <input ref="nameInput" v-model="form.name" data-test="project-name" class="app-field-input proj-name" type="text" :placeholder="tr('projectModal.exPortalDoCliente')" maxlength="200" />
            </FormField>
            <div class="proj-grid">
              <FormField :label="tr('projectModal.versao')">
                <input v-model="form.version" data-test="project-version" class="app-field-input" type="text" :placeholder="tr('projectModal.ex100')" maxlength="50" />
              </FormField>
              <FormField :label="tr('projectModal.grupo')">
                <select v-model="form.groupId" data-test="project-group" class="app-field-select">
                  <option value="">{{ tr('projectModal.semGrupo') }}</option>
                  <option v-for="o in groupOptions(groups)" :key="o.id" :value="o.id">{{ o.label }}</option>
                </select>
              </FormField>
            </div>
          </section>

          <section class="card">
            <h3 class="card-title"><span class="card-num">2</span>{{ tr('projectModal.classificacao') }}</h3>
            <div class="proj-field">
              <span class="app-field-label" id="lbl-type">{{ tr('common.tipo') }}</span>
              <div class="pills" role="radiogroup" aria-labelledby="lbl-type" data-test="project-type">
                <button v-for="(label, value) in PROJECT_TYPE_LABELS" :key="value" type="button" role="radio" class="pill" :class="{ 'is-on': form.type === value }" :aria-checked="form.type === value" :data-test="`type-${value}`" @click="form.type = value">
                  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path v-for="d in TYPE_ICONS[value].split('|')" :key="d" :d="d" /></svg>
                  {{ label }}
                </button>
              </div>
            </div>
            <div class="proj-field">
              <span class="app-field-label" id="lbl-status">{{ tr('common.situacao') }}</span>
              <div class="pills" role="radiogroup" aria-labelledby="lbl-status" data-test="project-status">
                <button v-for="(label, value) in PROJECT_STATUS_LABELS" :key="value" type="button" role="radio" class="pill pill--status" :class="{ 'is-on': form.status === value }" :style="{ '--sc': STATUS_COLORS[value] }" :aria-checked="form.status === value" :data-test="`status-${value}`" @click="form.status = value">
                  <span class="dot" aria-hidden="true" />{{ label }}
                </button>
              </div>
            </div>
          </section>

          <section class="card">
            <h3 class="card-title"><span class="card-num">3</span>{{ tr('projectModal.financeiro') }}</h3>
            <div class="proj-grid">
              <FormField :label="tr('projectModal.valorPlanejado')">
                <div class="money"><span aria-hidden="true">R$</span><input v-model="form.planned" data-test="project-planned" class="app-field-input" type="text" inputmode="decimal" :placeholder="tr('projectModal.gastoEsperadoEx50000')" /></div>
              </FormField>
              <FormField :label="tr('projectModal.valorDeRetorno')">
                <div class="money"><span aria-hidden="true">R$</span><input v-model="form.returned" data-test="project-return" class="app-field-input" type="text" inputmode="decimal" :placeholder="tr('projectModal.ganhoEconomiaEx120000')" /></div>
              </FormField>
            </div>
            <p v-if="roi !== null" class="roi" :class="{ 'roi--neg': roi < 0 }" data-test="project-roi">{{ tr('projectModal.retornoEsperadoDe') }} <b>{{ roi }}%</b> {{ tr('projectModal.sobreOValorPlanejado') }}</p>
            <p v-else class="proj-hint">{{ tr('projectModal.oValorEstimadoECalculado') }}</p>
          </section>

          <section class="card">
            <h3 class="card-title"><span class="card-num">4</span>{{ tr('projectModal.repositorios') }} <small class="card-count">{{ repos.length }}</small></h3>
            <div data-test="repos-panel" class="repos">
              <ul v-if="repos.length" class="repos-list" data-test="repos-list">
                <li v-for="(r, i) in repos" :key="r.url" class="repo">
                  <span class="repo-prov" data-test="repo-provider">{{ REPOSITORY_PROVIDER_LABELS[repositoryProvider(r.url)] }}</span>
                  <span class="repo-info">
                    <b :title="r.name">{{ r.name }}</b>
                    <small :title="r.url">{{ r.url }}<template v-if="r.branch"> · {{ r.branch }}</template></small>
                  </span>
                  <button type="button" class="repo-x" :aria-label="`Remover ${r.name}`" data-test="repo-remove" @click="removeRepo(i)">
                    <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
                  </button>
                </li>
              </ul>
              <p v-else class="repos-empty" data-test="repos-empty">{{ tr('projectModal.nenhumRepositorioAdicionado') }}</p>
              <div class="repo-add" @keydown.enter.prevent="tryAdd">
                <input v-model="draft.url" data-test="repo-url" class="app-field-input repo-url" type="text" :placeholder="tr('projectModal.httpsGithubComEmpresaProjeto')" :aria-label="tr('projectModal.enderecoDoRepositorio')" />
                <input v-model="draft.name" data-test="repo-name" class="app-field-input" type="text" :placeholder="tr('projectModal.nomeOpcional')" :aria-label="tr('projectModal.nomeDoRepositorio')" />
                <input v-model="draft.branch" data-test="repo-branch" class="app-field-input" type="text" :placeholder="tr('projectModal.branchOpcional')" :aria-label="tr('projectModal.branch')" />
                <button type="button" class="app-btn app-btn--outline repo-btn" data-test="repo-add" @click="tryAdd">{{ tr('common.adicionar') }}</button>
              </div>
              <p v-if="repoError" class="proj-erro" role="alert" data-test="repo-error">{{ repoError }}</p>
            </div>
          </section>

          <p v-if="error" class="proj-erro" role="alert" data-test="project-error">{{ error }}</p>
        </div>

        <footer class="proj-footer">
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="project-save" :disabled="saving">{{ saving ? tl('Salvando...') : project ? tl('Salvar alterações') : tl('Criar projeto') }}</button>
        </footer>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.proj-backdrop { position: fixed; inset: 0; z-index: 50; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151585; backdrop-filter: blur(4px); }
.proj { position: relative; display: flex; flex-direction: column; width: 46rem; max-width: 100%; max-height: calc(100vh - 2rem); overflow: hidden; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.proj-hero { position: relative; display: flex; flex: none; align-items: center; gap: 1rem; padding: 1.25rem 1.6rem; overflow: hidden; color: #fff; background: linear-gradient(135deg, #43234a 0%, #6e3f75 55%, #d6b98c 130%); }
.proj-hero-glow { position: absolute; top: -90%; right: -8%; width: 17rem; height: 17rem; pointer-events: none; background: radial-gradient(circle, #ffffff40 0%, #fff0 70%); }
.proj-badge { position: relative; display: inline-flex; flex: none; align-items: center; justify-content: center; width: 3rem; height: 3rem; background-color: #ffffff26; border: 1px solid #ffffff59; border-radius: 14px; box-shadow: 0 0 0 5px #ffffff1a; }
.proj-heading { position: relative; display: flex; flex-direction: column; min-width: 0; }
.proj-title { font-size: 1.25rem; font-weight: 800; letter-spacing: -0.01em; }
.proj-subtitle { font-size: 0.83rem; color: #ffffffdb; }
.proj-x { position: absolute; top: 0.8rem; right: 0.8rem; display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: #fff; cursor: pointer; background-color: #ffffff2e; border: none; border-radius: 50%; }
.proj-x:hover { background-color: #ffffff4d; }
.proj-body { display: flex; flex-direction: column; gap: 0.9rem; padding: 1.2rem 1.6rem; overflow-y: auto; background: var(--c-canvas); }
.card { display: flex; flex-direction: column; gap: 0.9rem; min-width: 0; padding: 1rem 1.15rem 1.1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 14px; }
.card-title { display: flex; align-items: center; gap: 0.55rem; margin: 0; font-size: var(--fs-sm); font-weight: 800; letter-spacing: 0.04em; text-transform: uppercase; color: var(--c-ink); }
.card-num { display: inline-flex; align-items: center; justify-content: center; width: 1.35rem; height: 1.35rem; font-size: 0.72rem; color: var(--c-primary); background: var(--c-primary-50); border-radius: 50%; }
.card-count { padding: 0.05rem 0.5rem; font-size: 0.7rem; color: var(--c-primary); background: var(--c-primary-50); border-radius: 99px; }
.proj-name { font-size: 1.02rem; font-weight: 600; }
.proj-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 1rem; }
.proj-field { display: flex; flex-direction: column; gap: 0.45rem; }
.proj-field .app-field-label { margin: 0; }
.pills { display: flex; flex-wrap: wrap; gap: 0.45rem; }
.pill { display: inline-flex; align-items: center; gap: 0.45rem; padding: 0.42rem 0.85rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: 1.5px solid var(--c-border); border-radius: 99px; transition: all var(--dur-1) var(--ease); }
.pill:hover { color: var(--c-primary); border-color: var(--c-primary-200); }
.pill:focus-visible { outline: none; box-shadow: var(--ring); }
.pill.is-on { color: var(--c-primary-600); background: var(--c-primary-50); border-color: var(--c-primary); box-shadow: 0 0 0 3px color-mix(in srgb, var(--c-primary) 14%, transparent); }
.pill--status.is-on { color: var(--sc); background: color-mix(in srgb, var(--sc) 11%, white); border-color: var(--sc); box-shadow: 0 0 0 3px color-mix(in srgb, var(--sc) 15%, transparent); }
.dot { width: 0.55rem; height: 0.55rem; background: var(--sc); border-radius: 50%; }
.money { display: flex; align-items: stretch; }
.money span { display: inline-flex; align-items: center; padding: 0 0.7rem; font-size: var(--fs-sm); font-weight: 700; color: var(--c-text-muted); background: var(--c-surface-3); border: 1px solid var(--c-border-strong); border-right: 0; border-radius: var(--radius-sm) 0 0 var(--radius-sm); }
.money input { min-width: 0; border-top-left-radius: 0; border-bottom-left-radius: 0; }
.roi { margin: 0; padding: 0.5rem 0.75rem; font-size: var(--fs-sm); color: #1a6c4a; background: #def2e8; border-radius: 10px; }
.roi--neg { color: var(--c-danger); background: var(--c-danger-bg); }
.proj-hint { margin: 0; font-size: 0.78rem; color: var(--c-text-muted); }
.proj-erro { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.proj-footer { display: flex; flex: none; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.6rem 1.1rem; background: var(--c-surface); border-top: 1px solid var(--c-border); }
.proj-tpl { display: flex; flex-direction: column; gap: 0.6rem; padding: 0.8rem 0.9rem; background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: 14px; }
.proj-tpl small { font-size: 0.76rem; color: var(--c-text-muted); }
.proj-tpl-row { display: flex; flex-wrap: wrap; align-items: flex-end; justify-content: space-between; gap: 0.8rem; }
.proj-tpl-chips { display: flex; flex-wrap: wrap; gap: 0.35rem; }
.proj-tpl-chip { padding: 0.12rem 0.6rem; font-size: 0.72rem; font-weight: 700; color: var(--c-primary-600); background: var(--c-surface); border: 1px solid var(--c-primary-200); border-radius: 99px; }
.proj-tpl-date { max-width: 12rem; }
.repos { display: flex; flex-direction: column; gap: 0.6rem; min-width: 0; }
.repos-list { display: flex; flex-direction: column; gap: 0.4rem; max-height: 11rem; margin: 0; padding: 0 0.2rem 0 0; overflow-y: auto; list-style: none; }
.repo { display: flex; align-items: center; gap: 0.6rem; padding: 0.45rem 0.6rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: 10px; }
.repo-prov { flex: none; padding: 0.15rem 0.5rem; font-size: 0.64rem; font-weight: 800; letter-spacing: 0.04em; text-transform: uppercase; color: #fff; background: linear-gradient(135deg, #6e3f75, #8a52a3); border-radius: 99px; }
.repo-info { display: flex; flex: 1; flex-direction: column; min-width: 0; line-height: 1.25; }
.repo-info b, .repo-info small { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.repo-info b { font-size: var(--fs-sm); color: var(--c-ink); }
.repo-info small { font-size: 0.72rem; color: var(--c-text-muted); }
.repo-x { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.6rem; height: 1.6rem; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 0; border-radius: 50%; }
.repo-x:hover { color: var(--c-danger); background: color-mix(in srgb, var(--c-danger) 12%, transparent); }
.repos-empty { margin: 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.repo-add { display: grid; grid-template-columns: 1fr 1fr auto; gap: 0.5rem; }
.repo-url { grid-column: 1 / -1; }
.repo-btn { grid-column: 3; grid-row: 2; }
@media (max-width: 560px) { .proj-grid { grid-template-columns: 1fr; } .repo-add { grid-template-columns: 1fr; } .repo-btn { grid-column: 1; grid-row: auto; } .proj-body, .proj-footer { padding-inline: 1rem; } }
@media (prefers-reduced-motion: reduce) { .pill { transition: none; } }
</style>
