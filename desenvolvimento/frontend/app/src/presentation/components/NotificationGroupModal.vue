<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, reactive, ref, watch } from 'vue'
import {
  ALL_CATEGORIES, CATEGORIES, GROUP_TEMPLATES, MAX_MEMBERS, initials, parseRecipients,
  type NotificationCategory, type NotificationGroup, type NotificationGroupInput, type Recipient,
} from '@/domain/projectNotifications/ProjectNotifications'
import FormField from './FormField.vue'
import ToggleSwitch from './ToggleSwitch.vue'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; group: NotificationGroup | null; error?: string; saving?: boolean }>()
const emit = defineEmits<{ close: []; save: [input: NotificationGroupInput] }>()

const form = reactive<{ name: string; description: string; active: boolean; categories: NotificationCategory[]; members: Recipient[] }>({
  name: '', description: '', active: true, categories: [], members: [],
})
const draft = ref('')
const invalid = ref<string[]>([])
const template = ref('')

watch(() => props.open, (open) => {
  if (!open) return
  const g = props.group
  Object.assign(form, g
    ? { name: g.name, description: g.description, active: g.active, categories: [...g.categories], members: g.members.map((m) => ({ ...m })) }
    : { name: '', description: '', active: true, categories: [], members: [] })
  draft.value = ''
  invalid.value = []
  template.value = ''
})

const isOn = (c: NotificationCategory) => form.categories.includes(c)
const toggle = (c: NotificationCategory) => { form.categories = isOn(c) ? form.categories.filter((x) => x !== c) : [...form.categories, c] }
const allOn = computed(() => form.categories.length === ALL_CATEGORIES.length)

function applyTemplate(id: string) {
  const t = GROUP_TEMPLATES.find((x) => x.id === id)!
  template.value = id
  form.categories = [...t.categories]
  if (!form.name.trim()) form.name = t.label
  if (!form.description.trim()) form.description = t.description
}

function addMembers() {
  const { added, invalid: bad } = parseRecipients(draft.value, form.members)
  const room = MAX_MEMBERS - form.members.length
  form.members = [...form.members, ...added.slice(0, Math.max(0, room))]
  invalid.value = [...bad, ...(added.length > room ? [tr('notificationGroupModal.limiteDeMaxMembersSignatarios', { MAX_MEMBERS })] : [])]
  draft.value = bad.length || added.length > room ? bad.join(', ') : ''
}
const removeMember = (email: string) => { form.members = form.members.filter((m) => m.email !== email) }

const submit = () => {
  if (draft.value.trim()) addMembers() // o que foi digitado e não confirmado também entra
  emit('save', { name: form.name, description: form.description, active: form.active, categories: [...form.categories], members: form.members.map((m) => ({ ...m })) })
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="gm-backdrop" data-test="group-modal" @click.self="emit('close')">
      <form class="gm" novalidate @submit.prevent="submit">
        <button type="button" class="gm-x" :aria-label="tr('common.fechar')" @click="emit('close')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
        </button>
        <div class="gm-hero">
          <span class="gm-title">{{ group ? tl('Editar grupo de signatários') : tl('Novo grupo de signatários') }}</span>
          <p class="gm-sub">{{ tr('notificationGroupModal.definaQuemRecebeEMail') }}</p>
        </div>

        <div class="gm-body">
          <div v-if="!group" class="gm-templates" role="group" :aria-label="tr('notificationGroupModal.modelosDeGrupo')">
            <span class="gm-templates-label">{{ tr('notificationGroupModal.comecarDeUmModelo') }}</span>
            <button v-for="t in GROUP_TEMPLATES" :key="t.id" type="button" class="gm-chip" :class="{ on: template === t.id }" :title="t.description" :data-test="`template-${t.id}`" @click="applyTemplate(t.id)">{{ t.label }}</button>
          </div>

          <div class="gm-grid">
            <FormField :label="tr('notificationGroupModal.nomeDoGrupo')" required>
              <input v-model="form.name" data-test="group-name" class="app-field-input" type="text" maxlength="80" :placeholder="tr('notificationGroupModal.exDiretoria')" />
            </FormField>
            <div class="gm-active">
              <span class="gm-label">{{ tr('common.situacao') }}</span>
              <ToggleSwitch v-model="form.active" :label="form.active ? tl('Ativo — recebe notificações') : tl('Pausado — não recebe')" />
            </div>
          </div>
          <FormField :label="tr('common.descricao')">
            <input v-model="form.description" data-test="group-description" class="app-field-input" type="text" maxlength="200" :placeholder="tr('notificationGroupModal.exQuemAprovaMudancasDe')" />
          </FormField>

          <section>
            <div class="gm-row">
              <span class="gm-label">{{ tr('notificationGroupModal.oQueEsteGrupoRecebe') }} <small data-test="cat-count">{{ tr('notificationGroupModal.lengthDeLength2', { length: form.categories.length, length2: ALL_CATEGORIES.length }) }}</small></span>
              <button type="button" class="gm-link" data-test="toggle-all" @click="form.categories = allOn ? [] : [...ALL_CATEGORIES]">{{ allOn ? tl('Limpar') : tl('Selecionar todos') }}</button>
            </div>
            <div class="gm-cats" role="group" :aria-label="tr('notificationGroupModal.tiposDeNotificacao')">
              <button v-for="c in CATEGORIES" :key="c.id" type="button" class="gm-cat" :class="{ on: isOn(c.id) }" :style="{ '--cc': c.color }" :aria-pressed="isOn(c.id)" :data-test="`cat-${c.id}`" @click="toggle(c.id)">
                <span class="gm-cat-ico"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path v-for="d in c.icon" :key="d" :d="d" /></svg></span>
                <span class="gm-cat-text"><b>{{ c.label }}</b><small>{{ c.description }}</small></span>
                <span class="gm-cat-check" aria-hidden="true"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.4" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 5 5L20 7" /></svg></span>
              </button>
            </div>
          </section>

          <section>
            <div class="gm-row">
              <span class="gm-label">{{ tr('notificationGroupModal.signatarios') }} <small data-test="member-count">{{ form.members.length }}/{{ MAX_MEMBERS }}</small></span>
            </div>
            <div class="gm-add">
              <input v-model="draft" data-test="member-input" class="app-field-input" type="text" :placeholder="tr('notificationGroupModal.eMailsSeparadosPorVirgula')" :aria-label="tr('notificationGroupModal.adicionarSignatarios')" @keydown.enter.prevent="addMembers" @paste="() => $nextTick(addMembers)" />
              <button type="button" class="app-btn app-btn--outline" data-test="member-add" :disabled="!draft.trim()" @click="addMembers">{{ tr('common.adicionar') }}</button>
            </div>
            <p v-if="invalid.length" class="gm-invalid" role="alert" data-test="member-invalid">{{ tr('notificationGroupModal.ignoradoN', { n: invalid.join('; ') }) }}</p>
            <ul v-if="form.members.length" class="gm-members" data-test="member-list">
              <li v-for="m in form.members" :key="m.email" class="gm-member" data-test="member">
                <span class="gm-avatar" aria-hidden="true">{{ initials(m.name || m.email) }}</span>
                <span class="gm-member-text"><b>{{ m.name || m.email.split('@')[0] }}</b><small>{{ m.email }}</small></span>
                <button type="button" class="gm-remove" :aria-label="`Remover ${m.email}`" data-test="member-remove" @click="removeMember(m.email)">
                  <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
                </button>
              </li>
            </ul>
            <p v-else class="gm-hint">{{ tr('notificationGroupModal.nenhumSignatarioAindaOGrupo') }}</p>
          </section>

          <p v-if="error" class="gm-erro" role="alert" data-test="group-error">{{ error }}</p>
        </div>

        <div class="gm-footer">
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="group-save" :disabled="saving">{{ saving ? tl('Salvando...') : tl('Salvar grupo') }}</button>
        </div>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.gm-backdrop { position: fixed; inset: 0; z-index: 50; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151580; backdrop-filter: blur(3px); }
.gm { position: relative; width: 44rem; max-width: calc(100vw - 2rem); max-height: calc(100vh - 2rem); overflow-y: auto; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 20px; box-shadow: var(--shadow-lg); animation: gm-in 0.16s ease-out; }
@keyframes gm-in { from { opacity: 0; transform: translateY(8px) scale(0.98); } to { opacity: 1; transform: none; } }
@media (prefers-reduced-motion: reduce) { .gm { animation: none; } }
.gm-x { position: absolute; top: 0.75rem; right: 0.75rem; z-index: 1; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: #fff; cursor: pointer; background: #ffffff2e; border: none; border-radius: 50%; }
.gm-x:hover { background: #ffffff4d; }
.gm-hero { display: flex; flex-direction: column; gap: 0.3rem; padding: 1.4rem 1.75rem 1.2rem; color: #fff; background: linear-gradient(135deg, #43234a 0%, #6e3f75 55%, #d6b98c 130%); }
.gm-title { font-size: 1.2rem; font-weight: 800; letter-spacing: -0.01em; }
.gm-sub { margin: 0; font-size: 0.82rem; color: #ffffffd0; }
.gm-body { display: flex; flex-direction: column; gap: 1.1rem; padding: 1.35rem 1.6rem; }
.gm-templates { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; }
.gm-templates-label { margin-right: 0.3rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); }
.gm-chip { padding: 0.28rem 0.8rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.gm-chip:hover { color: var(--c-primary); background: var(--c-primary-50); border-color: var(--c-primary-200); }
.gm-chip.on { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-color: transparent; }
.gm-chip:focus-visible { outline: none; box-shadow: var(--ring); }
.gm-grid { display: grid; grid-template-columns: 1fr auto; gap: 1rem; align-items: start; }
.gm-active { display: flex; flex-direction: column; }
.gm-label { display: block; margin-bottom: var(--space-2); font-size: var(--fs-sm); font-weight: 600; color: var(--c-text); }
.gm-label small { margin-left: 0.4rem; font-weight: 700; color: var(--c-primary); }
.gm-row { display: flex; align-items: baseline; justify-content: space-between; }
.gm-link { padding: 0; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); cursor: pointer; background: none; border: none; }
.gm-link:hover { text-decoration: underline; }

.gm-cats { display: grid; grid-template-columns: 1fr 1fr; gap: 0.55rem; }
.gm-cat { --cc: #6e3f75; position: relative; display: flex; align-items: flex-start; gap: 0.7rem; padding: 0.65rem 0.8rem; font: inherit; text-align: left; color: var(--c-text); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 14px; transition: all var(--dur-1) var(--ease); }
.gm-cat:hover { border-color: color-mix(in srgb, var(--cc) 45%, var(--c-border)); }
.gm-cat:focus-visible { outline: none; box-shadow: var(--ring); }
.gm-cat.on { background: color-mix(in srgb, var(--cc) 8%, var(--c-surface)); border-color: var(--cc); box-shadow: 0 0 0 1px var(--cc); }
.gm-cat-ico { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: var(--cc); background: color-mix(in srgb, var(--cc) 12%, transparent); border-radius: 10px; transition: all var(--dur-1) var(--ease); }
.gm-cat.on .gm-cat-ico { color: #fff; background: linear-gradient(135deg, var(--cc), color-mix(in srgb, var(--cc) 70%, #fff)); box-shadow: 0 8px 14px -8px var(--cc); }
.gm-cat-text { display: flex; flex: 1; flex-direction: column; min-width: 0; gap: 0.1rem; line-height: 1.3; }
.gm-cat-text b { font-size: var(--fs-sm); color: var(--c-ink); }
.gm-cat-text small { font-size: 0.72rem; color: var(--c-text-muted); }
.gm-cat-check { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.2rem; height: 1.2rem; color: transparent; border: 1.5px solid var(--c-border-strong); border-radius: 50%; }
.gm-cat.on .gm-cat-check { color: #fff; background: var(--cc); border-color: var(--cc); }

.gm-add { display: flex; gap: 0.6rem; }
.gm-add .app-field-input { flex: 1; min-width: 0; }
.gm-invalid { margin: 0.4rem 0 0; font-size: var(--fs-xs); font-weight: 600; color: var(--c-danger); }
.gm-hint { margin: 0.5rem 0 0; font-size: 0.78rem; color: var(--c-text-muted); }
.gm-members { display: grid; grid-template-columns: 1fr 1fr; gap: 0.45rem; margin: 0.7rem 0 0; padding: 0; list-style: none; }
.gm-member { display: flex; align-items: center; gap: 0.6rem; min-width: 0; padding: 0.4rem 0.5rem 0.4rem 0.45rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: 12px; }
.gm-avatar { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; font-size: 0.68rem; font-weight: 800; color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-radius: 50%; }
.gm-member-text { display: flex; flex: 1; flex-direction: column; min-width: 0; line-height: 1.25; }
.gm-member-text b { overflow: hidden; font-size: var(--fs-sm); text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.gm-member-text small { overflow: hidden; font-size: 0.7rem; text-overflow: ellipsis; white-space: nowrap; color: var(--c-text-muted); }
.gm-remove { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.5rem; height: 1.5rem; color: var(--c-text-muted); cursor: pointer; background: none; border: none; border-radius: 50%; }
.gm-remove:hover { color: var(--c-danger); background: var(--c-danger-bg); }
.gm-erro { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.gm-footer { display: flex; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.6rem 1.3rem; }
@media (max-width: 640px) { .gm-cats, .gm-members, .gm-grid { grid-template-columns: 1fr; } }
</style>
