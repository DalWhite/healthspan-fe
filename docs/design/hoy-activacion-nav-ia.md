# Hoy: activación simplificada + IA de navegación — spec UX/UI

**Card**: t_1d93b7be · **Autora**: UX · **Fecha**: 2026-12-14
**Estado**: spec para implementación por `pau` (NO implementación). Wireframes: `docs/design/prototypes/hoy-activacion-nav-ia-t_1d93b7be.html` (frames A–H, tokens v1.1).
**Fuentes verificadas contra origin/main (2592b83)**: `ux-audit-2026-12-13.md` §2, DESIGN.md §4 y §5.1–5.3, `Pages/Exercises/TodayWorkout.razor` (1748 líneas — el 1559 de la auditoría es un número obsoleto; 2592b83 ≡ origin/main para este fichero, el código auditado ES el actual), `NavMenu.razor`, `MainLayout.razor:79-106`, `wwwroot/css/app.css`.

---

## 0. Hechos verificados (base de la spec)

1. **Las tres pantallas ya son excluyentes** (TodayWorkout.razor:47-56): activación (`_session is null`), en curso, resumen. Una a la vez. ✓
2. **La rama de activación ya tiene** (§5.1 parcialmente cumplido): CompletedCard (hoy completado) · ActivationCard (plan guiado Ready) · EmptyState first-run · **↻ Repetir «X»** (duplica la última sesión → aterriza en registro con el copy ya puesto, editable, sin wizard ✓) · **Últimas 2 sesiones** (`RecentSessionRows = _recentWorkouts.Take(2)` ✓) · **chip de racha** discreto ✓.
3. **GAP A — sin CTA primario si no hay plan hoy**: cuando `_guidedState = Hidden` (usuario sin coach / API sin plan) y no es first-run, la pantalla de activación NO tiene acción principal: solo ↻ Repetir + listas pasivas. §5.1 exige «▶ Empezar entreno (1 toque, sin wizard)». Este es el hueco del «no se muestra la información importante».
4. **GAP B — el formulario «Añadir ejercicio» es incondicional** (TodayWorkout.razor:332-362): está FUERA de las tres ramas `@if`, así que se pinta también en la pantalla de activación y en el resumen. Es literalmente «el panel de control en la pantalla de activación».
5. **GAP C — la pantalla en curso es un panel de control**: tres filas de chips de intención siempre visibles (modalidad 156-173 · objetivo principal 174-184 · secundarios 185-208), creador de bloques inline tras el toggle «Bloque» (211-244), y el formulario inline de abajo (gap B). §5.2: la pantalla de registro debe ser log-first (bloques/tablas de series), no configuración.
6. **`StartWorkout()`** (1005): POST `/Workouts/today {Date, CreateNew}` → asigna `_session`, carga catálogo y previous loads. El FAB de MainLayout (`?start=1` → `OnInitializedAsync` → `StartWorkout`) ya funciona. **Cualquier CTA manual debe reutilizar `StartWorkout()` tal cual** — no crear caminos nuevos.
7. **ActivationCard está anclado por tests** (`GuidedEntryUiTests`: `.hs-guided-*`, `button.hs-cta-guided`, thumb, signed chip): no se toca su interior.
8. **Nav desktop**: drawer de 5 grupos / 14 links (+1 solo trainer) vs los 5 slots de §4; dos entradas «Historial» (training/history + wellbeing/activities); la account menu del top bar duplica 5 links de Salud + Trainees → «dos sistemas de navegación simultáneos» (§4 prohibido). El bottom nav móvil (MainLayout:79-106) YA cumple §4 — el que diverge es desktop.
9. **Enlaces internos a rutas legacy**: solo `CreateWorkout.razor:101` (`/exercises/types`). Todos los enlaces de edición ya usan la canónica `/training/history/{id}/edit`.
10. CSS existente reutilizable: `.hs-cta` / `.hs-cta-primary` / `.hs-cta-secondary` (app.css:5830-5868), `.hs-cta-guided` (5960), `.hs-today-recent` (5983), `.hs-today-streak` (6038), `.hs-today-intent` (4144), `.hs-fab` (487).

---

## 1. Hoy: activación-first

### 1.1 Matriz de estados (above-the-fold)

| Estado (`_session`, `_guidedState`) | CTA primario | Debajo |
|---|---|---|
| Plan guiado Ready | ActivationCard «▶ Empezar sesión de hoy» (existente, **no se toca**) | ↻ Repetir · racha · últimas 2 |
| Hoy completado | CompletedCard (existente, **no se toca**) | ↻ Repetir (si aplica) · racha · últimas 2 |
| **Sin plan hoy (NUEVO — frame B)** | **Tarjeta CTA manual «▶ Empezar entreno» → `StartWorkout()`** | ↻ Repetir · racha · últimas 2 |
| First-run | EmptyState (existente; su CTA «Empezar ahora» → Biblioteca se queda) | sin form inline |
| En curso | — (pantalla de log, 1.3) | — |
| Resumen | — (TodaySessionSummary, no se toca) | — |

### 1.2 Tarjeta CTA manual (frame B) — la pieza nueva

- Contenedor: misma chrome que ActivationCard (`hs-surface`, radio 14px) pero **acentro neutral** (nada de acento guiado): clase nueva `hs-today-manual-cta`.
- Contenido: micro-label «SIN PLAN PARA HOY» · CTA primario **«▶ Empezar entreno»** (`.hs-cta .hs-cta-primary`, alto ≥44px) · helper «Registra tus series sobre la marcha; puedes añadir ejercicios durante la sesión.»
- Debajo, sin cambios: ↻ Repetir (si hay última sesión) · racha · últimas 2.
- **Fuera de esta pantalla**: el formulario «Añadir ejercicio» (gap B). El usuario sin plan entra con 1 toque (CTA) y añade ejercicios desde la pantalla en curso (+1 toque al botón del sheet). Entrada→primera serie loggeada = 2 toques + formulario; el wizard nunca aparece.
- Justificación: el flujo principal del owner (sin coach) recupera una acción primaria de un toque; §5.1 + queja del owner.

### 1.3 Pantalla en curso: log-first (frames D/E/F)

Qué se **quita de siempre-visible**:
1. **Las tres filas de chips de intención (156-208) + el botón «También entrenas para» (199-208)** → fuera. La intención ya se muestra de forma compacta en la **session bar** (chips de intent, ~137-152): esos chips pasan a ser **botones** (con un «✎» visible y aria-label «Editar objetivo del entreno») que abren el **sheet de objetivo** (frame E: chips de modalidad, objetivo principal, objetivos secundarios; guardar → reutiliza `SetIntentAsync` / `ToggleSecondaryGoalAsync` tal cual). Una sola visualización de intención, editable desde la session bar.
   - Intención por defecto al start manual: la de la última sesión si existe; fallback Fuerza/Hipertrofia. (Si la API devuelve defaults en `StartWorkoutSessionResource`, usar esos.)
2. **El formulario inline de abajo (332-362)** → botón **full-width «＋ Añadir ejercicio»** (`.hs-cta-secondary`, borde dashed) al final de la lista de ejercicios, que abre un **sheet/dialog con el ExerciseCreationForm existente** (frame F; mismos parámetros 348-361, incluido `WorkoutIdResolver` y `OnSessionUpdated`). El alert de error del catálogo (336-347) se mueve dentro del sheet con su Reintentar.
3. **Gatear el formulario**: el MudPaper 332-362 pasa a vivir DENTRO de `@if (_session is not null && !_showSummary)`. Esto arregla además que hoy se pinte en el resumen.

Qué se **mantiene** (decisión + tradeoff):
- **Creador de bloques** (211-244): ya es opt-in (toggle «Bloque» en la session bar). Moverlo a sheet añadiría toques a una power-feature sin ganarlo → se queda inline tras el toggle, justo debajo de la session bar.
- **Selector de sesión** (122-134): solo aparece con ≥2 sesiones el mismo día (raro) → se queda.
- Session bar (chips de intent + «N/N ejercicios · N series» + «Bloque»), bloques como cards, `TodayExerciseLog` con PreviousText, FAB «Finalizar»: se quedan (§5.2 ya cumplido en lo esencial).

### 1.4 Copy nuevo (ES, listo para usar)

El paso ES completo es la card 2; aquí solo las cadenas nuevas:

| Contexto | Cadena |
|---|---|
| Micro-label tarjeta manual | `SIN PLAN PARA HOY` |
| CTA manual | `▶ Empezar entreno` |
| Helper | `Registra tus series sobre la marcha; puedes añadir ejercicios durante la sesión.` |
| Chip de intent de la session bar (editable) | `Fuerza · Hipertrofia ✎` (aria-label `Editar objetivo del entreno`) |
| Sheet objetivo (título) | `Objetivo del entreno` |
| Botón añadir (en log) | `＋ Añadir ejercicio` |
| Sheet añadir (título) | `Añadir ejercicio` |

### 1.5 Fuera de alcance (seguimiento)

- **Timer de sesión en el log manual** (§5.2): hoy solo existe RestRing en el flujo guiado; el log manual no tiene timer. → card de seguimiento (no bloquea esta).
- CompletedCard / ActivationCard / EmptyState / resumen: sin cambios.

---

## 2. IA de navegación desktop

### 2.1 Propuesta (frames G/H)

**Sidebar (≥1000px), de arriba abajo:**
1. **CTA «Registrar entreno»** (el que ya existe, context-aware → «Finalizar entreno» con sesión activa) = equivalente desktop del FAB.
2. **4 destinos primarios en el orden de §4**: Hoy · Historial · Insights · Biblioteca.
3. **Grupo «Más»** (`MudNavGroup` colapsable, **colapsado por defecto**, icono Apps): lista plana ordenada por dominio — Salud (Resumen de salud · Análisis de sangre · Biomarcadores · Valoraciones) → Entrenamiento (Mis rutinas) → Bienestar (Registrar actividad · Historial de bienestar) → Coaching (Trainees, solo rol trainer).

**Interpretación de §4 documentada** (decisión de diseño, no ambigua): §4 pide «los mismos 5 destinos en el mismo orden». El FAB es un slot; en desktop su análogo primario es el CTA ya existente anclado arriba del sidebar (en móvil el FAB está anclado abajo-centro = posición primaria). Los 4 destinos navegables mantienen el orden relativo de §4. Un «+» como 3er ítem de una lista vertical rompería el orden de escaneo; se descarta.

**Account menu (top bar, avatar)**: solo alcance de cuenta — Mi perfil · Premium · Ajustes · Cerrar sesión. **Se eliminan de ahí** los 4 links de Salud y Trainees (ahora viven solo en el sidebar). El account menu es un menú de usuario, no un sistema de navegación de destinos → «nunca dos sistemas simultáneos» queda cumplido (interpretación documentada).

### 2.2 Criterio de clasificación (para los 14+1 destinos)

- **Primario (4+CTA)**: destinos del bucle de tarea diario de §4: activar (CTA), revisar lo hecho (Historial), ver progreso (Insights), elegir ejercicio (Biblioteca). Hoy es la home.
- **«Más»**: destinos que son (a) fuera del bucle diario, (b) de dominio específico (datos de salud, bienestar), (c) con gating de rol (trainer), o (d) de cuenta.
- **Regla de promoción** (documentada, no automática): si analítica muestra que un destino de «Más» supera el 20% de las sesiones semanales durante 2 meses consecutivos, se propone subirlo a primario.

### 2.3 Mapeo actual → propuesto (los 15 items)

| # | Item actual (NavMenu.razor) | Ruta | Propuesto | Placement |
|---|---|---|---|---|
| 1 | Health · Dashboard | /health/dashboard | **Resumen de salud** | Más › Salud |
| 2 | Health · Blood Tests | /health/blood-tests | **Análisis de sangre** | Más › Salud |
| 3 | Health · Biomarkers | /health/biomarkers | **Biomarcadores** | Más › Salud |
| 4 | Health · Assessments | /health/assessments | **Valoraciones** | Más › Salud |
| 5 | Training · Hoy | /training/today | **Hoy** | Primario 1 |
| 6 | Training · Historial | /training/history | **Historial** | Primario 2 |
| 7 | Training · Biblioteca | /training/library | **Biblioteca** | Primario 4 |
| 8 | Training · Mis rutinas | /training/routines | **Mis rutinas** | Más › Entrenamiento |
| 9 | Training · Insights | /training/insights | **Insights** | Primario 3 |
| 10 | Bienestar · Registrar | /wellbeing/register | **Registrar actividad** | Más › Bienestar |
| 11 | Bienestar · Historial | /wellbeing/activities | **Historial de bienestar** | Más › Bienestar |
| 12 | Coaching · Trainees | /trainees | **Trainees** | Más › Coaching (solo trainer) |
| 13 | Account · Personal Profile | /health/profile | **Mi perfil** | Account menu |
| 14 | Account · Premium | /billing | **Premium** | Account menu |
| 15 | Account · Account & Settings | /settings | **Ajustes** | Account menu |

Top bar: fuera 1-4 y 12; dentro 13-15 + Cerrar sesión.

### 2.4 Dedupe de «Historial»

- «Historial» primario = entrenamiento (/training/history).
- El de bienestar se renombra **«Historial de bienestar»** y baja a «Más» (ruta intacta). Etiqueta desambigua; ambos destinos siguen a 1 clic de distancia; cero duplicados en el tramo primario.

---

## 3. Migración de rutas duplicadas

### 3.1 Inventario verificado (origin/main)

| Ruta legacy | Fichero | Tipo | Canónica | Acción |
|---|---|---|---|---|
| /workouts | Workouts.razor (dual @page) | duplicada | /training/history | quitar @page legacy + stub |
| /exercises | Exercises.razor (título «Training History») | legacy-only | /training/history | stub redirect; borrar fichero 1 release después |
| /exercises/types | ExerciseTypes.razor (dual @page) | duplicada | /training/library | quitar @page legacy + stub |
| /health | Health/Dashboard.razor (dual @page) | duplicada | /health/dashboard | quitar @page legacy + stub |
| /profile | Health/Profile.razor (dual con /training/insights) | duplicada + nombre engañoso | /training/insights | quitar @page legacy + stub |
| /exercises/types/create · /{id}/edit · /{id}/details/{trainee?} | CreateExerciseTypes · EditExerciseType · ExerciseTypeDetails | sub-rutas legacy | verificar equivalentes bajo /training/library; si no existen, se mantienen (no están en nav) | fase B |
| /exercises/create/{trainee?} · /exercises/edit/{id} | CreateExercises · EditExercise | sub-rutas legacy | ídem (editar logged ya canónico: /training/history/{id}/edit) | fase B |

**Fase A (esta card)**: los 5 duplicados de nivel superior + fix de `CreateWorkout.razor:101` (`/exercises/types` → `/training/library`).
**Fase B (siguiente ciclo)**: stubs de sub-rutas tras verificar con `git grep '@page' -- Pages/Training/` si existe equivalente canónica.

### 3.2 Stub de redirect

- Componente razor mínimo: `@page "/<legacy>"` + `@code { protected override Task OnInitializedAsync() { NavigationManager.NavigateTo("<canonical>", replaceChildren: true); return Task.CompletedTask; } }` — sin UI, `replaceChildren: true` para no ensuciar el stack de back.
- Quitar el @page legacy del componente dual y añadir el stub en el **mismo commit** (si se quita sin stub, los bookmarks rompen).
- **Codificación**: CreateExerciseTypes, ExerciseTypes, Exercises y TraineeFavExerciseTypes tienen **BOM UTF-8** delante del `@page` — los stubs nuevos van sin BOM; no «limpiar» BOMs en ediciones ajenas.
- **Baja**: tras 1 release con 0 hits en logs del servidor, borrar stubs y ficheros legacy (Exercises.razor, /profile…).
- Limpieza cosmética opcional (no bloquea): Profile.razor aloja la canónica /training/insights desde Pages/Health/ — mover el fichero a Pages/Training/ en un PR aparte.

---

## 4. Brief de implementación para Pau

Orden = commits/PRs independientes, de menor a mayor riesgo:

1. **NavMenu.razor** — reescribir ítems: CTA existente + 4 primarios (orden §4) + grupo «Más» colapsado por defecto + Trainees con gating de rol. Etiquetas ES del mapeo §2.3. Actualizar aria-labels.
2. **MainLayout.razor (top bar)** — account menu reducido a Mi perfil / Premium / Ajustes / Cerrar sesión; quitar 4 links de Salud + Trainees; aria-label del avatar «Account and health sections» → «Cuenta».
3. **Redirects fase A** — 5 stubs + fix CreateWorkout.razor:101. Mismo commit por par (quitar dual @page + stub).
4. **TodayWorkout.razor** (1748 líneas — **alto riesgo, fichero monolito; solo ediciones aditivas, cero refactors en esta card**):
   a. Tarjeta CTA manual en la rama de activación (después de ActivationCard, antes de ↻ Repetir) → reutiliza `StartWorkout()`.
   b. Mover el MudPaper «Añadir ejercicio» (332-362) dentro de la rama en curso y convertirlo en botón «＋ Añadir ejercicio» + sheet con el ExerciseCreationForm existente (mismos parámetros; alert de catálogo dentro del sheet).
   c. Hacer clicable el chip de intent de la session bar (span 146 → button con «✎» + aria-label «Editar objetivo del entreno») que abre el sheet; eliminar las 3 filas de chips (154-208) y el botón «También entrenas para» (reutilizar `SetIntentAsync`, `ToggleSecondaryGoalAsync`, `IntentChipClass`, `SpanishModalityLabel`, `SpanishGoalLabel` tal cual dentro del sheet).
   d. **No tocar**: interior de ActivationCard/CompletedCard/EmptyState (anclados por GuidedEntryUiTests), wiring `?start=1`/FAB, selector de sesión, creador de bloques, ↻ Repetir, recientes, racha.
5. **app.css** — `hs-today-manual-cta` (chrome de card neutral, derivado de la chrome de ActivationCard), variante button del chip de intent (`hs-today-session-bar-intent` como `<button>`: mismo aspecto de chip + cursor/focus-visible), estilos del sheet de intención/añadir (reutilizar los del sheet de FE3 si son genéricos; si no, patrón MudDialog con los tokens v1.1).
6. **Tests bUnit** — los GuidedEntryUiTests existentes deben pasar **sin cambios**; nuevos: (a) activación con `_guidedState=Hidden` muestra CTA manual y NO contiene el form de añadir; (b) resumen no contiene el form; (c) el chip de intent de la session bar es un button con aria-label «Editar objetivo del entreno» y el DOM ya no contiene las filas de chips de intención; (d) NavMenu = 4 primarios + «Más» + CTA. (El flaky CsvImportProgressTests.CancelledJob es conocido y ajeno — rerun de CI si salta.)
7. **QA visual** — 390px y 1024px; touch targets ≥44px en CTA manual y botón añadir; focus-visible en «✎ Editar»; sheet con focus trap.

**Riesgos concretos**:
- ExerciseCreationForm dentro de MudDialog: verificar que no depende de cascade de página (usa `WorkoutIdResolver` callback y `OnSessionUpdated` → debería ser portable; confirmar en QA con test bUnit de apertura).
- El sheet en móvil debe respetar el safe-area y no tapar el FAB «Finalizar» (FAB z-index por encima o sheet con scroll interno).
- No eliminar routes legacy en el mismo PR que cambia Hoy (rollback independiente).

---

## 5. Acceptance de esta card

- [x] Spec con wireframes (HTML: frames A–H) y descripción precisa de cada cambio.
- [x] Brief accionable para pau (ficheros, orden, riesgos del monolito).
- [x] Mapeo actual→propuesto de los 15 items de nav (§2.3).
- [x] Plan de migración de rutas duplicadas (§3, inventario verificado contra origin/main).
- [x] Post como comentario en la card + ruta del fichero.