<script setup lang="ts">
import { reactive, ref, watch } from 'vue'
import type { CodeRepository, Project, ProjectGroup, ProjectInput, ProjectStatus, ProjectType } from '@/domain/projects/Project'
import { PROJECT_STATUS_LABELS, PROJECT_TYPE_LABELS, REPOSITORY_PROVIDER_LABELS } from '@/domain/projects/Project'
import { groupOptions, repositoryProvider, validateRepositories } from '@/domain/projects/ProjectRules'
import { parseMoney } from '@/domain/resources/Resource'
import { DomainError } from '@/domain/shared/DomainError'
import FormField from './FormField.vue'

const props = defineProps<{ open: boolean; project: Project | null; groups: ProjectGroup[]; defaultGroupId: string | null; error?: string; saving?: boolean }>()
const emit = defineEmits<{ close: []; save: [input: ProjectInput] }>()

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
    repoError.value = e instanceof DomainError ? e.message : 'Não foi possível adicionar o repositório.'
    return false
  }
}
const removeRepo = (i: number) => { repos.value = repos.value.filter((_, idx) => idx !== i) }

const money = (v: number | undefined) => (v ? v.toFixed(2).replace('.', ',') : '')

watch(() => props.open, (open) => {
  if (!open) return
  const p = props.project
  Object.assign(form, {
    name: p?.name ?? '', type: p?.type ?? 'Web', version: p?.version ?? '', status: p?.status ?? 'Planned',
    groupId: p ? (p.groupId ?? '') : (props.defaultGroupId ?? ''),
    planned: money(p?.plannedValue), returned: money(p?.returnValue),
  })
  repos.value = (p?.repositories ?? []).map((r) => ({ ...r }))
  resetDraft()
})

const submit = () => {
  if (!tryAdd()) return
  emit('save', { name: form.name, type: form.type, version: form.version, status: form.status, groupId: form.groupId || null, plannedValue: form.planned.trim() ? parseMoney(form.planned) : 0, returnValue: form.returned.trim() ? parseMoney(form.returned) : 0, repositories: repos.value })
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="proj-backdrop" data-test="project-modal" @click.self="emit('close')">
      <form class="proj" novalidate @submit.prevent="submit">
        <button type="button" class="proj-x" aria-label="Fechar" @click="emit('close')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
        </button>
        <div class="proj-hero">
          <span class="proj-hero-glow" aria-hidden="true" />
          <span class="proj-badge">
            <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M10 10.5 8 13l2 2.5" /><path d="m14 10.5 2 2.5-2 2.5" /><path d="M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z" /></svg>
          </span>
          <span class="proj-title">{{ project ? 'Editar projeto' : 'Novo projeto' }}</span>
          <p class="proj-subtitle">Informe os dados do projeto de sistemas.</p>
        </div>
        <div class="proj-body">
          <FormField label="Nome do projeto" required>
            <input v-model="form.name" data-test="project-name" class="app-field-input" type="text" placeholder="ex.: Portal do Cliente" />
          </FormField>
          <div class="proj-grid">
            <FormField label="Tipo">
              <select v-model="form.type" data-test="project-type" class="app-field-select">
                <option v-for="(label, value) in PROJECT_TYPE_LABELS" :key="value" :value="value">{{ label }}</option>
              </select>
            </FormField>
            <FormField label="Versão">
              <input v-model="form.version" data-test="project-version" class="app-field-input" type="text" placeholder="ex.: 1.0.0" />
            </FormField>
          </div>
          <div class="proj-grid">
            <FormField label="Situação">
              <select v-model="form.status" data-test="project-status" class="app-field-select">
                <option v-for="(label, value) in PROJECT_STATUS_LABELS" :key="value" :value="value">{{ label }}</option>
              </select>
            </FormField>
            <FormField label="Grupo">
              <select v-model="form.groupId" data-test="project-group" class="app-field-select">
                <option value="">Sem grupo</option>
                <option v-for="o in groupOptions(groups)" :key="o.id" :value="o.id">{{ o.label }}</option>
              </select>
            </FormField>
          </div>
          <div class="proj-grid">
            <FormField label="Valor planejado (R$)">
              <input v-model="form.planned" data-test="project-planned" class="app-field-input" type="text" inputmode="decimal" placeholder="Gasto esperado, ex.: 50.000,00" />
            </FormField>
            <FormField label="Valor de retorno (R$)">
              <input v-model="form.returned" data-test="project-return" class="app-field-input" type="text" inputmode="decimal" placeholder="Ganho/economia, ex.: 120.000,00" />
            </FormField>
          </div>
          <fieldset class="repos" data-test="repos-panel">
            <legend>Repositórios <small>{{ repos.length }}</small></legend>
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
            <p v-else class="repos-empty" data-test="repos-empty">Nenhum repositório adicionado.</p>
            <div class="repo-add" @keydown.enter.prevent="tryAdd">
              <input v-model="draft.url" data-test="repo-url" class="app-field-input repo-url" type="text" placeholder="https://github.com/empresa/projeto.git" aria-label="Endereço do repositório" />
              <input v-model="draft.name" data-test="repo-name" class="app-field-input" type="text" placeholder="Nome (opcional)" aria-label="Nome do repositório" />
              <input v-model="draft.branch" data-test="repo-branch" class="app-field-input" type="text" placeholder="Branch (opcional)" aria-label="Branch" />
              <button type="button" class="app-btn app-btn--outline repo-btn" data-test="repo-add" @click="tryAdd">Adicionar</button>
            </div>
            <p v-if="repoError" class="proj-erro" role="alert" data-test="repo-error">{{ repoError }}</p>
          </fieldset>
          <p class="proj-hint">O valor estimado é calculado pelo cronograma (recursos × duração) e acompanha a execução das atividades.</p>
          <p v-if="error" class="proj-erro" role="alert" data-test="project-error">{{ error }}</p>
        </div>
        <div class="proj-footer">
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">Cancelar</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="project-save" :disabled="saving">{{ saving ? 'Salvando...' : 'Salvar' }}</button>
        </div>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.proj-backdrop { position: fixed; inset: 0; z-index: 50; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151580; backdrop-filter: blur(3px); }
.proj { position: relative; width: 36rem; max-width: calc(100vw - 2rem); max-height: calc(100vh - 2rem); overflow-y: auto; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.proj-x { position: absolute; top: 0.7rem; right: 0.7rem; z-index: 1; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: #fff; cursor: pointer; background-color: #ffffff2e; border: none; border-radius: 50%; }
.proj-x:hover { background-color: #ffffff4d; }
.proj-hero { position: relative; display: flex; flex-direction: column; align-items: center; gap: 0.6rem; padding: 1.6rem 1.75rem 1.3rem; overflow: hidden; text-align: center; color: #fff; background: linear-gradient(135deg, #6e3f75 0%, #d6b98c 100%); }
.proj-hero-glow { position: absolute; top: -60%; left: 50%; width: 18rem; height: 18rem; pointer-events: none; background: radial-gradient(circle, #fff3 0%, #fff0 70%); transform: translate(-50%); }
.proj-badge { position: relative; display: inline-flex; align-items: center; justify-content: center; width: 3.1rem; height: 3.1rem; background-color: #ffffff26; border: 1px solid #ffffff59; border-radius: 50%; box-shadow: 0 0 0 6px #ffffff1f; }
.proj-title { position: relative; font-size: 1.15rem; font-weight: 800; letter-spacing: -0.01em; }
.proj-subtitle { position: relative; margin: 0; font-size: 0.83rem; color: #ffffffde; }
.proj-body { display: flex; flex-direction: column; gap: 1rem; padding: 1.35rem 1.5rem; }
.proj-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 1rem; }
.proj-hint { margin: -0.4rem 0 0; font-size: 0.78rem; color: var(--c-text-muted); }
.proj-erro { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.proj-footer { display: flex; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.5rem 1.25rem; }
.repos { display: flex; flex-direction: column; gap: 0.6rem; min-width: 0; margin: 0; padding: 0.8rem 0.9rem 0.9rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: 14px; }
.repos legend { padding: 0 0.4rem; font-size: var(--fs-sm); font-weight: 700; color: var(--c-ink); }
.repos legend small { font-weight: 600; color: var(--c-text-muted); }
.repos-list { display: flex; flex-direction: column; gap: 0.4rem; max-height: 13rem; margin: 0; padding: 0 0.2rem 0 0; overflow-y: auto; list-style: none; }
.repo { display: flex; align-items: center; gap: 0.6rem; padding: 0.45rem 0.6rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 10px; }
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
@media (max-width: 560px) { .proj-grid { grid-template-columns: 1fr; } .repo-add { grid-template-columns: 1fr; } .repo-btn { grid-column: 1; grid-row: auto; } }
</style>
