<script setup lang="ts">
import { useI18n } from '../i18n'
import { ref } from 'vue'
import type { ProjectGroupNode } from '@/domain/projects/Project'
const { tr, tl } = useI18n()

const props = withDefaults(defineProps<{ node: ProjectGroupNode; selectedId: string | null; depth?: number }>(), { depth: 0 })
const emit = defineEmits<{ select: [id: string]; 'add-subgroup': [id: string]; 'drop-project': [groupId: string]; 'delete-group': [id: string] }>()

const open = ref(true)
const dropTarget = ref(false)

function onDrop() {
  dropTarget.value = false
  emit('drop-project', props.node.id)
}
</script>

<template>
  <div>
    <div
      class="group-tree-row" :class="{ 'is-active': selectedId === node.id, 'is-drop-target': dropTarget }"
      :style="{ paddingLeft: `${depth}rem` }" data-test="group-row"
      @dragover.prevent="dropTarget = true" @dragleave="dropTarget = false" @drop.prevent="onDrop"
    >
      <button v-if="node.children.length" type="button" class="group-tree-toggle" :title="open ? tl('Recolher grupo') : tl('Expandir grupo')" data-test="group-toggle" @click="open = !open">
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" :class="{ 'is-open': open }"><path d="M9 18l6-6-6-6" /></svg>
      </button>
      <span v-else class="group-tree-toggle-spacer" />
      <button type="button" class="group-tree-label" data-test="group-select" @click="emit('select', node.id)">
        <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 7a1 1 0 0 1 1-1h5l2 2h9a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V7z" /></svg>
        <span>{{ node.name }}</span>
      </button>
      <button type="button" class="group-tree-add" :title="tr('groupTreeItem.novoSubgrupo')" data-test="group-add-sub" @click="emit('add-subgroup', node.id)">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14" /><path d="M5 12h14" /></svg>
      </button>
      <button type="button" class="group-tree-del" :title="tr('groupTreeItem.excluirGrupo')" :aria-label="tr('groupTreeItem.excluirOGrupoName', { name: node.name })" data-test="group-delete" @click="emit('delete-group', node.id)">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg>
      </button>
    </div>
    <div v-if="open && node.children.length" class="group-tree-children">
      <GroupTreeItem
        v-for="child in node.children" :key="child.id" :node="child" :selected-id="selectedId" :depth="depth + 1"
        @select="emit('select', $event)" @add-subgroup="emit('add-subgroup', $event)" @drop-project="emit('drop-project', $event)" @delete-group="emit('delete-group', $event)"
      />
    </div>
  </div>
</template>

<style scoped>
.group-tree-row { display: flex; align-items: center; gap: 0.3rem; border-radius: 0.4rem; }
.group-tree-row:hover { background-color: #f5eff6; }
.group-tree-row:hover .group-tree-add { opacity: 1; }
.group-tree-row.is-active { background-color: #f5eff6; }
.group-tree-row.is-active .group-tree-label { color: var(--c-primary); }
.group-tree-row.is-drop-target { background-color: var(--t-primary-bg); outline: 2px dashed #6e3f75; outline-offset: -2px; }
.group-tree-toggle, .group-tree-toggle-spacer { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.4rem; height: 1.4rem; color: #a3a09d; cursor: pointer; background: none; border: none; }
.group-tree-toggle svg { transition: transform 0.15s; }
.group-tree-toggle svg.is-open { transform: rotate(90deg); }
.group-tree-label { display: flex; flex: auto; align-items: center; gap: 0.5rem; min-width: 0; padding: 0.45rem 0.3rem; font-size: 0.85rem; font-weight: 600; text-align: left; color: #333; cursor: pointer; background: none; border: none; }
.group-tree-label span { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.group-tree-add { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.4rem; height: 1.4rem; color: var(--c-primary); cursor: pointer; background: none; border: none; border-radius: 0.3rem; opacity: 0; transition: opacity 0.15s; }
.group-tree-add:hover { background-color: var(--t-primary-bg); }
.group-tree-add:focus-visible { opacity: 1; }
.group-tree-children { display: flex; flex-direction: column; }

/* ---- Visual moderno ---- */
.group-tree-row { border-radius: var(--radius-md); transition: all var(--dur-1) var(--ease); }
.group-tree-row.is-active { background: linear-gradient(135deg, #6e3f7524, #6e3f750d); box-shadow: inset 3px 0 0 #6e3f75; }
.group-tree-del { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.4rem; height: 1.4rem; margin-right: 0.15rem; color: var(--c-danger-solid); cursor: pointer; background: none; border: none; border-radius: 0.3rem; opacity: 0; transition: opacity 0.15s, background-color 0.15s; }
.group-tree-row:hover .group-tree-del, .group-tree-del:focus-visible { opacity: 1; }
.group-tree-del:hover { color: var(--c-danger); background-color: var(--c-danger-bg); }
@media (hover: none) { .group-tree-del, .group-tree-add { opacity: 0.7; } }
</style>
