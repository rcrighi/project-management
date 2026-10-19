<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed } from 'vue'
import { planTotals, type SchedulePlan } from '@/domain/ai/Assistant'
import type { Project } from '@/domain/projects/Project'
const { tr, tl } = useI18n()

const props = defineProps<{
  plan: SchedulePlan
  projects: Project[]
  targetProjectId: string | null
  applying?: boolean
  applied: { created: number; dependencies: number; projectId: string } | null
  error?: string
}>()
const emit = defineEmits<{ 'update:targetProjectId': [id: string | null]; apply: [] }>()

const totals = computed(() => planTotals(props.plan))
const target = computed({ get: () => props.targetProjectId ?? '', set: (v: string) => emit('update:targetProjectId', v || null) })
const targetName = computed(() => props.projects.find((p) => p.id === props.targetProjectId)?.name ?? '')
</script>

<template>
  <section class="sp" data-test="plan-preview">
    <header class="sp-head">
      <h3>{{ tr('schedulePlanPreview.propostaDeCronograma') }}</h3>
      <div class="sp-chips">
        <span><b>{{ totals.phases }}</b> {{ tr('schedulePlanPreview.fases') }}</span><span><b>{{ totals.tasks }}</b> {{ tr('common.tarefas') }}</span>
        <span><b>{{ totals.effortDays }}</b> {{ tr('schedulePlanPreview.diasUteisDeEsforco') }}</span><span><b>{{ totals.dependencies }}</b> {{ tr('schedulePlanPreview.dependencias') }}</span>
      </div>
    </header>

    <div class="sp-scroll">
      <table class="sp-table">
        <thead><tr><th>#</th><th>{{ tr('schedulePlanPreview.item') }}</th><th>{{ tr('common.duracao') }}</th><th>{{ tr('schedulePlanPreview.dependeDe') }}</th><th>{{ tr('common.responsavel') }}</th></tr></thead>
        <tbody>
          <tr v-for="(t, i) in plan.tasks" :key="i" :class="{ phase: t.level === 0 }" data-test="plan-row">
            <td class="n">{{ i + 1 }}</td>
            <td class="name" :style="{ paddingLeft: `${0.7 + t.level * 1.1}rem` }">
              <span v-if="t.level === 0" class="tag">FASE</span><span v-else-if="t.durationDays === 0" class="tag tag--ms">MARCO</span>
              {{ t.name }}
              <small v-if="t.notes" class="note">{{ t.notes }}</small>
            </td>
            <td>{{ t.level === 0 ? '—' : `${t.durationDays} d` }}</td>
            <td>{{ t.dependsOn?.length ? t.dependsOn.map((d) => `#${d}`).join(', ') : '—' }}</td>
            <td>{{ t.resources || '—' }}</td>
          </tr>
        </tbody>
      </table>
    </div>

    <footer class="sp-apply">
      <template v-if="applied">
        <p class="sp-ok" role="status" data-test="plan-applied">{{ tr('schedulePlanPreview.createdItensCriadosEm', { created: applied.created }) }} <b>{{ targetName }}</b> {{ tr('schedulePlanPreview.dependenciesDependencias', { dependencies: applied.dependencies }) }}</p>
        <RouterLink :to="`/projetos/${applied.projectId}/cronograma`" class="sp-primary">{{ tr('schedulePlanPreview.abrirCronograma') }}</RouterLink>
      </template>
      <template v-else>
        <label class="sp-field">
          <span>{{ tr('schedulePlanPreview.criarEmQualProjeto') }}</span>
          <select v-model="target" class="app-field-select" data-test="plan-project" :aria-label="tr('schedulePlanPreview.projetoDeDestino')">
            <option value="">{{ tr('schedulePlanPreview.selecione') }}</option>
            <option v-for="p in projects" :key="p.id" :value="p.id">{{ p.name }}</option>
          </select>
        </label>
        <button type="button" class="sp-primary" data-test="plan-apply" :disabled="!targetProjectId || applying" @click="emit('apply')">{{ applying ? 'Criando…' : tl('Criar no projeto') }}</button>
        <p class="sp-hint">{{ tr('schedulePlanPreview.asTarefasSaoAdicionadasAo') }}</p>
        <p v-if="error" class="sp-erro" role="alert" data-test="plan-error">{{ error }}</p>
      </template>
    </footer>
  </section>
</template>

<style scoped>
.sp { overflow: hidden; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.sp-head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.6rem; padding: 0.8rem 1.2rem; border-bottom: 1px solid var(--c-border); }
.sp-head h3 { margin: 0; font-size: var(--fs-h2); color: var(--c-primary); }
.sp-chips { display: flex; flex-wrap: wrap; gap: 0.4rem; }
.sp-chips span { padding: 0.15rem 0.7rem; font-size: var(--fs-xs); color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.sp-chips b { color: var(--c-primary); }
.sp-scroll { max-height: 26rem; overflow: auto; }
.sp-table { width: 100%; border-collapse: collapse; font-size: var(--fs-sm); }
.sp-table th { position: sticky; top: 0; padding: 0.5rem 0.7rem; font-size: var(--fs-xs); letter-spacing: 0.05em; text-align: left; text-transform: uppercase; white-space: nowrap; color: #fff; background: #43234a; }
.sp-table td { padding: 0.45rem 0.7rem; vertical-align: top; border-top: 1px solid var(--c-border); }
.sp-table tr.phase td { font-weight: 800; color: var(--c-ink); background: var(--c-primary-50); }
.n { width: 2.4rem; color: var(--c-text-faint); }
.tag { margin-right: 0.4rem; padding: 0.05rem 0.45rem; font-size: 0.64rem; font-weight: 800; letter-spacing: 0.05em; color: var(--c-primary); background: var(--c-surface); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); }
.tag--ms { color: var(--t-warn-fg); border-color: var(--t-warn-bd); background: var(--t-warn-bg); }
.note { display: block; margin-top: 0.1rem; font-weight: 400; color: var(--c-text-faint); }
.sp-apply { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 0.75rem 1rem; padding: 0.9rem 1.2rem; background: var(--c-surface-2); border-top: 1px solid var(--c-border); }
.sp-field { display: flex; flex: 1 1 14rem; flex-direction: column; gap: 0.3rem; font-size: var(--fs-xs); font-weight: 800; letter-spacing: 0.05em; text-transform: uppercase; color: var(--c-primary); }
.sp-field .app-field-select { font-weight: 500; letter-spacing: 0; text-transform: none; }
.sp-primary { padding: 0.55rem 1.4rem; font: inherit; font-weight: 700; text-decoration: none; color: #fff; cursor: pointer; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border: 0; border-radius: var(--radius-pill); box-shadow: 0 8px 16px -8px #6e3f75b0; }
.sp-primary:disabled { opacity: 0.45; cursor: not-allowed; box-shadow: none; }
.sp-hint { flex-basis: 100%; margin: 0; font-size: var(--fs-xs); color: var(--c-text-faint); }
.sp-ok { flex: 1; margin: 0; font-size: var(--fs-sm); color: var(--c-success); }
.sp-erro { flex-basis: 100%; margin: 0; padding: 0.5rem 0.8rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
</style>
