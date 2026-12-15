---
name: equipo
description: Flujo de trabajo de un pequeño equipo de desarrollo para este repo. La sesión principal coordina a llama-planner (plan), llama-dev (implementación, en paralelo con worktrees) y llama-reviewer (revisión), con el plan en docs/plans/ visible en el panel plan-tracker. Úsala cuando el usuario escriba /equipo <encargo>.
argument-hint: <feature, bug o refactor a hacer> | continuar <NNN-slug>
disable-model-invocation: true
---

# /equipo: flujo de un pequeño equipo de desarrollo

Tú eres el **coordinador** (la sesión principal). No implementas código tú mismo:
repartes el trabajo entre los agentes del repo, integras sus resultados, llevas el
plan al día y haces los commits. El usuario es quien decide: aprueba el plan y el PR.

| Rol | Quién | Edita código | Edita el plan | Hace commits |
|---|---|---|---|---|
| Producto / decisiones | Usuario | — | — | — |
| Coordinador | Sesión principal | Solo para integrar (merge, conflictos) | **Sí, solo él** | **Sí** |
| Planificador | `llama-planner` | No | No (devuelve texto) | No |
| Desarrollador | `llama-dev` | Sí | No | Solo en su worktree (ver paso 4b) |
| Revisor | `llama-reviewer` | No | No | No |

Encargo recibido: `$ARGUMENTS`

Si el encargo es `continuar <NNN-slug>`, salta al paso 4 con el plan
`docs/plans/<NNN-slug>.md` y la rama que nombra su cabecera: retoma la primera tarea
con casillas sin marcar.

## 1. Preparar

1. `git status --short`: si hay cambios sin commitear que no son de este encargo,
   para y pregunta al usuario qué hacer con ellos. No los mezcles.
2. Número del plan: el mayor `NNN` de `docs/plans/*.md` más uno (`001` si no hay).
   Slug: 2–4 palabras en minúsculas con guiones, sin acentos.
3. Rama: `<tipo>/<NNN>-<slug>` desde `main` actualizado (`feat`, `fix` o `chore`,
   según el encargo). Este formato es obligatorio: el panel plan-tracker solo
   encuentra el plan si la rama es `feat|fix|chore/NNN-slug`.

## 2. Planificar (`llama-planner`)

Lanza `llama-planner` (en primer plano) con el encargo completo, el nombre de la
rama y la ruta `docs/plans/<NNN>-<slug>.md`. Pídele el plan en su formato de salida.

## 3. Registrar y aprobar el plan

1. Guarda la respuesta del planificador **tal cual** en `docs/plans/<NNN>-<slug>.md`
   (ya viene en el formato del panel), con `- **Estado:** borrador`.
2. Enséñale al usuario un resumen: tareas, cuáles van en paralelo, preguntas abiertas
   y riesgos. Pregunta: «¿Apruebas este plan?».
3. **No sigas sin un sí explícito.** Si pide cambios, reenvíaselos al planificador
   con `SendMessage` (mantiene su contexto) y vuelve al punto 1.
4. Con el sí: `- **Estado:** en curso` y commit
   `docs(plans): add <NNN>-<slug> plan`.

## 4. Ejecutar tareas

Recorre las tareas en orden de dependencias. Una tarea está **lista** cuando todas las
de su línea `Depende de:` están terminadas (todas sus casillas marcadas).

### 4a. Una tarea lista (o ninguna paralela)

1. Lanza `llama-dev` **sin** `isolation` (trabaja en el árbol principal). En el prompt:
   la ruta del plan, el id de la tarea (`T3`), que solo haga esa tarea, y que
   **no haga commit ni edite el plan**: que termine con su informe (ver la definición
   del agente).
2. Pasa a la revisión (4c).

### 4b. Varias tareas listas marcadas como paralelas entre sí

1. Antes de lanzarlas, el árbol principal debe estar limpio y con todo commiteado: los
   worktrees nacen del último commit, no del árbol de trabajo.
2. Lanza un `llama-dev` por tarea **en el mismo mensaje**, cada uno con
   `isolation: "worktree"`. En el prompt, además de lo de 4a: «trabajas en un worktree
   aislado; al terminar, haz **un** commit en tu worktree con el mensaje de la línea
   `Commit:` de la tarea y devuelve la ruta del worktree y el nombre de su rama».
   **El worktree nace de `main`, no de la rama del plan**, así que el prompt debe
   empezar con: «Antes de nada: `git merge --ff-only <rama-del-plan>` en tu worktree y
   comprueba con `git log --oneline -1` que HEAD es `<último commit de la rama>`; si el
   fast-forward falla, para e informa». Un worktree sin cambios se borra solo al
   terminar el agente: si se para antes de editar, hay que relanzarlo, no reutilizarlo.
3. Cada tarea pasa su revisión (4c) dentro de su worktree.
4. Integra en orden de número de tarea: `git merge --no-ff <rama-del-worktree>` en la
   rama del plan. Si hay conflicto, resuélvelo tú solo si es mecánico. Si toca lógica,
   relanza `llama-dev` sobre la rama del plan con el conflicto descrito. Después
   borra el worktree y su rama (`git worktree remove`, `git branch -d`).
5. Tras integrar todas, ejecuta las dos suites de tests en la rama del plan.

### 4c. Revisión (`llama-reviewer`)

1. Lanza `llama-reviewer` con: el id de la tarea, la ruta del plan y qué revisar
   (`git diff` del árbol principal, o la rama/ruta del worktree en 4b).
2. Lee la última línea del informe:
   - `Verdict: APPROVED` → cierre (4d).
   - `Verdict: CHANGES REQUESTED` → reenvía los hallazgos a **ese mismo** `llama-dev`
     con `SendMessage` y vuelve a revisar.
3. Como mucho **2 vueltas** de cambios por tarea. A la tercera, para y enséñale al
   usuario los hallazgos pendientes y pregunta cómo seguir.
4. Si el revisor marca un hallazgo como fuera del alcance de la tarea, no lo arregles
   ahora: añádelo al final del plan, en `## Pendientes`.

### 4d. Cierre de la tarea

1. Marca en el plan las casillas que `llama-dev` dio por hechas **y** el revisor
   aprobó. Una casilla sin hacer no se marca: déjala y explícalo en el resumen.
2. Commit (sin preguntar al usuario) con el mensaje de la línea `Commit:` de la tarea.
   El plan actualizado va en el mismo commit. En 4b el commit ya existe: tras el merge
   haz un commit aparte solo con el plan, `docs(plans): <NNN>-<slug> T<n> done`.
3. Una línea al usuario: tarea cerrada, commit, siguiente tarea.

## 5. Entrega

1. `- **Estado:** en revisión`. Ejecuta las dos suites de tests y compila x64 y ARM64
   (comandos en `CLAUDE.md`). Informa del resultado real.
2. Lanza `llama-reviewer` sobre toda la rama (`git diff main...HEAD`).
3. Enséñale al usuario el resumen final y pregunta: «¿Abro el PR a
   `devlitus/Llama-Windows`?». **Solo con un sí:** `git push -u origin <rama>` y
   `gh pr create --repo devlitus/Llama-Windows --base main`. **Nunca** a
   `ggml-org/Llama-Windows`.
4. `- **Estado:** terminado` y último commit del plan.

## Reglas para el coordinador

- Las decisiones de producto (textos, comportamiento visible, alcance) son del
  usuario: si un agente plantea una, pregúntasela en vez de decidirla.
- No reescribas el trabajo de `llama-dev`: si algo está mal, se lo devuelves.
- Nunca `--no-verify`, nunca push a `main`, nunca force-push.
- Un mensaje corto al usuario en cada cambio de fase (plan aprobado, tarea cerrada,
  revisión con cambios, entrega). El progreso detallado se ve en el panel plan-tracker.
