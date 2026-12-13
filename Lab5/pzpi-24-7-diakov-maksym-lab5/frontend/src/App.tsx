import { useState } from 'react'
import type { FormEvent } from 'react'
import { api, setToken, clearToken } from './api'
import './App.css'

type Auth = {
  userId: string
  name: string
  email: string
  role: string
  accessToken: string
  expiresAt: string
}

type Row = {
  id: string
  name?: string
  serialNumber?: string
  status?: string
  material?: string
  isActive?: boolean
  role?: string
  email?: string
  containerId?: string
  deviceId?: string
  sealTypeId?: string
  previousTestId?: string
  plannedDurationSeconds?: number
  humidityThreshold?: number
}

type ListResponse = Row[] | { items: Row[] }

type Page =
  | 'dashboard'
  | 'containers'
  | 'devices'
  | 'seal-types'
  | 'tests'
  | 'admin'

const navigation: { id: Page; label: string }[] = [
  { id: 'dashboard', label: 'Огляд системи' },
  { id: 'containers', label: 'Контейнери' },
  { id: 'devices', label: 'Пристрої IoT' },
  { id: 'seal-types', label: 'Типи ущільнень' },
  { id: 'tests', label: 'Випробування' },
  { id: 'admin', label: 'Адміністрування' },
]

async function list(path: string): Promise<Row[]> {
  const result = await api<ListResponse>(path)
  if (Array.isArray(result)) return result
  if (Array.isArray(result.items)) return result.items
  throw new Error('Невідомий формат відповіді API')
}

const post = (body: object): RequestInit => ({
  method: 'POST',
  body: JSON.stringify(body),
})

function App() {
  const [user, setUser] = useState<Auth | null>(null)
  const [page, setPage] = useState<Page>('dashboard')
  const [register, setRegister] = useState(false)
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')
  const [message, setMessage] = useState('')
  const [busy, setBusy] = useState(false)

  const [containers, setContainers] = useState<Row[]>([])
  const [devices, setDevices] = useState<Row[]>([])
  const [seals, setSeals] = useState<Row[]>([])
  const [tests, setTests] = useState<Row[]>([])
  const [users, setUsers] = useState<Row[]>([])

  const [details, setDetails] = useState<unknown>(null)

  async function refresh() {
    const results = await Promise.all([
      list('/containers'),
      list('/devices'),
      list('/seal-types'),
      list('/tests'),
    ])

    setContainers(results[0])
    setDevices(results[1])
    setSeals(results[2])
    setTests(results[3])
  }

  async function run(action: () => Promise<void>) {
    setBusy(true)
    setError('')
    setMessage('')

    try {
      await action()
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e))
    } finally {
      setBusy(false)
    }
  }

  async function authenticate(e: FormEvent<HTMLFormElement>) {
    e.preventDefault()

    await run(async () => {
      const result = await api<Auth>(
        register ? '/auth/register' : '/auth/login',
        post(register
          ? { name, email, password }
          : { email, password }),
      )

      setToken(result.accessToken)
      setUser(result)
      setPassword('')
      setPage('dashboard')
      await refresh()
    })
  }

  function logout() {
    clearToken()
    setUser(null)
    setDetails(null)
    setError('')
    setMessage('')
    setUsers([])
    setContainers([])
    setDevices([])
    setSeals([])
    setTests([])
  }

  function navigate(next: Page) {
    setPage(next)
    setDetails(null)
    setError('')
    setMessage('')

    if (next === 'admin') {
      void run(async () => {
        setUsers(await list('/admin/users'))
      })
    }
  }

  function create(e: FormEvent<HTMLFormElement>) {
    e.preventDefault()

    const form = e.currentTarget
    const data = new FormData(form)
    const value = (key: string) => String(data.get(key) ?? '')

    void run(async () => {
      let body: object

      switch (page) {
        case 'containers':
          body = {
            name: value('name'),
            serialNumber: value('serialNumber'),
            description: value('description'),
          }
          break

        case 'devices':
          body = {
            name: value('name'),
            serialNumber: value('serialNumber'),
            isActive: true,
          }
          break

        case 'seal-types':
          body = {
            name: value('name'),
            material: value('material'),
            description: value('description'),
          }
          break

        case 'tests':
          body = {
            containerId: value('containerId'),
            deviceId: value('deviceId'),
            sealTypeId: value('sealTypeId'),
            operatorId: user?.userId,
            plannedDurationSeconds: Number(value('duration')),
            humidityThreshold: Number(value('threshold')),
            notes: value('notes'),
            previousTestId: value('previousTestId') || null,
          }
          break

        default:
          return
      }

      await api(`/${page}`, post(body))
      form.reset()
      await refresh()
      setMessage('Запис успішно створено')
    })
  }

  function lifecycle(id: string, action: string) {
    void run(async () => {
      const options: RequestInit =
        action === 'cancel'
          ? post({ reason: 'Скасовано оператором' })
          : action === 'finish'
            ? post({ notes: 'Завершено через веб-клієнт' })
            : { method: 'POST' }

      const result = await api(`/tests/${id}/${action}`, options)
      await refresh()
      setDetails(result)
      setMessage('Операцію виконано')
    })
  }

  function inspect(path: string) {
    void run(async () => {
      setDetails(await api(path))
    })
  }

  function updateAccess(id: string, role: string, isActive: boolean) {
    void run(async () => {
      await api(`/admin/users/${id}/access`, {
        method: 'PUT',
        body: JSON.stringify({ role, isActive }),
      })

      setUsers(await list('/admin/users'))
      setMessage('Права доступу оновлено')
    })
  }

  function saveSettings(e: FormEvent<HTMLFormElement>) {
    e.preventDefault()
    const data = new FormData(e.currentTarget)

    void run(async () => {
      setDetails(await api('/settings', {
        method: 'PUT',
        body: JSON.stringify({
          defaultHumidityThreshold: Number(data.get('threshold')),
          defaultTestDurationSeconds: Number(data.get('duration')),
        }),
      }))
      setMessage('Налаштування збережено')
    })
  }

  if (!user) {
    return (
      <main className="auth-page">
        <form className="auth-card" onSubmit={authenticate}>
          <div className="brand-icon">LG</div>
          <div className="eyebrow">LEAKGUARD / CONTROL SYSTEM</div>

          <h1>{register ? 'Реєстрація' : 'Вхід до системи'}</h1>
          <p>Моніторинг герметичності контейнерів</p>

          {register && (
            <label>
              Ім'я
              <input required value={name}
                onChange={e => setName(e.target.value)} />
            </label>
          )}

          <label>
            Електронна пошта
            <input type="email" required value={email}
              onChange={e => setEmail(e.target.value)} />
          </label>

          <label>
            Пароль
            <input type="password" required
              minLength={register ? 8 : 1}
              value={password}
              onChange={e => setPassword(e.target.value)} />
          </label>

          {error && <div className="error">{error}</div>}

          <button disabled={busy}>
            {busy ? 'Завантаження...' : register ? 'Створити акаунт' : 'Увійти'}
          </button>

          <button type="button" className="secondary"
            onClick={() => setRegister(!register)}>
            {register ? 'Повернутися до входу' : 'Зареєструватися'}
          </button>
        </form>
      </main>
    )
  }

  const rows =
    page === 'containers' ? containers :
    page === 'devices' ? devices :
    page === 'seal-types' ? seals :
    page === 'tests' ? tests : users

  return (
    <div className="layout">
      <aside className="sidebar">
        <div className="brand">
          <div className="brand-icon">LG</div>
          <div>
            <strong>LeakGuard</strong>
            <small>CONTROL SYSTEM</small>
          </div>
        </div>

        <div className="nav-label">КЕРУВАННЯ</div>

        <nav>
          {navigation
            .filter(n => n.id !== 'admin' || user.role === 'Admin')
            .map(n => (
              <button key={n.id}
                className={page === n.id ? 'nav active' : 'nav'}
                disabled={busy}
                onClick={() => navigate(n.id)}>
                {n.label}
              </button>
            ))}
        </nav>

        <div className="profile">
          <strong>{user.name}</strong>
          <small>{user.role}</small>
          <button className="secondary" disabled={busy}
            onClick={logout}>Вийти</button>
        </div>
      </aside>

      <main className="workspace">
        <header>
          <div>
            <div className="eyebrow">LEAKGUARD / WORKSPACE</div>
            <h1>{navigation.find(n => n.id === page)?.label}</h1>
          </div>

          <button className="secondary" disabled={busy}
            onClick={() => void run(refresh)}>Оновити дані</button>
        </header>

        {busy && <div className="notice">Виконується запит...</div>}
        {error && <div className="error">{error}</div>}
        {message && <div className="success">{message}</div>}

        {page === 'dashboard' ? (
          <>
            <section className="stats">
              {[
                ['Контейнери', containers.length],
                ['Пристрої', devices.length],
                ['Випробування', tests.length],
                ['Карантин', containers.filter(
                  c => c.status === 'Quarantined').length],
              ].map(([label, count]) => (
                <article className="stat" key={label}>
                  <span>{label}</span>
                  <strong>{count}</strong>
                </article>
              ))}
            </section>

            <section className="panel">
              <h2>Останні випробування</h2>

              {tests.length === 0 && <p>Випробувань поки немає.</p>}

              {tests.slice(0, 8).map(t => (
                <div className="data-row" key={t.id}>
                  <div>
                    <strong>
                      {containers.find(c => c.id === t.containerId)?.name
                        ?? t.containerId}
                    </strong>
                    <small>{t.id}</small>
                  </div>
                  <span className={`status ${t.status}`}>
                    {t.status}
                  </span>
                </div>
              ))}
            </section>
          </>
        ) : page === 'admin' ? (
          <>
            <section className="panel">
              <h2>Адміністрування системи</h2>
              <div className="actions">
                <button disabled={busy}
                  onClick={() => inspect('/admin/stats')}>
                  Статистика
                </button>
                <button disabled={busy}
                  onClick={() => inspect('/admin/audit?limit=100')}>
                  Журнал аудиту
                </button>
                <button disabled={busy}
                  onClick={() => inspect('/settings')}>
                  Налаштування
                </button>
              </div>

              <form className="form-grid" onSubmit={saveSettings}>
                <label>Поріг вологості, %
                  <input name="threshold" type="number" step="0.1"
                    min="0" max="100" defaultValue="80" required />
                </label>
                <label>Тривалість, с
                  <input name="duration" type="number"
                    min="1" max="86400" defaultValue="120" required />
                </label>
                <button disabled={busy}>Зберегти налаштування</button>
              </form>
            </section>

            <section className="panel">
              <h2>Користувачі</h2>
              {users.map(u => (
                <div className="data-row" key={u.id}>
                  <div>
                    <strong>{u.name}</strong>
                    <small>{u.email} / {u.role}</small>
                  </div>

                  {u.id !== user.userId && (
                    <div className="actions">
                      <button disabled={busy} className="secondary"
                        onClick={() => updateAccess(
                          u.id,
                          u.role === 'Admin' ? 'Operator' : 'Admin',
                          u.isActive ?? true)}>
                        Змінити роль
                      </button>
                      <button disabled={busy} className="secondary"
                        onClick={() => updateAccess(
                          u.id, u.role ?? 'Operator', !u.isActive)}>
                        {u.isActive ? 'Блокувати' : 'Активувати'}
                      </button>
                    </div>
                  )}
                </div>
              ))}
            </section>
          </>
        ) : (
          <>
            <section className="panel">
              <h2>Створення запису</h2>

              <form className="form-grid" onSubmit={create} key={page}>
                {page !== 'tests' && (
                  <label>Назва<input name="name" required /></label>
                )}

                {(page === 'containers' || page === 'devices') && (
                  <label>Серійний номер
                    <input name="serialNumber" required />
                  </label>
                )}

                {page === 'seal-types' && (
                  <label>Матеріал<input name="material" required /></label>
                )}

                {(page === 'containers' || page === 'seal-types') && (
                  <label>Опис<input name="description" /></label>
                )}

                {page === 'tests' && (
                  <>
                    <label>Контейнер
                      <select name="containerId" required>
                        <option value="">Оберіть контейнер</option>
                        {containers.map(c => (
                          <option key={c.id} value={c.id}>
                            {c.name} / {c.status}
                          </option>
                        ))}
                      </select>
                    </label>

                    <label>Пристрій IoT
                      <select name="deviceId" required>
                        <option value="">Оберіть пристрій</option>
                        {devices.filter(d => d.isActive).map(d => (
                          <option key={d.id} value={d.id}>{d.name}</option>
                        ))}
                      </select>
                    </label>

                    <label>Тип ущільнення
                      <select name="sealTypeId" required>
                        <option value="">Оберіть ущільнення</option>
                        {seals.map(s => (
                          <option key={s.id} value={s.id}>{s.name}</option>
                        ))}
                      </select>
                    </label>

                    <label>Тривалість, с
                      <input name="duration" type="number" min="1"
                        max="86400" defaultValue="10" required />
                    </label>

                    <label>Поріг вологості, %
                      <input name="threshold" type="number" min="0"
                        max="100" step="0.1" defaultValue="80" required />
                    </label>

                    <label>Попереднє випробування
                      <select name="previousTestId">
                        <option value="">Первинне випробування</option>
                        {tests.filter(t => t.status === 'Failed').map(t => (
                          <option key={t.id} value={t.id}>{t.id}</option>
                        ))}
                      </select>
                    </label>

                    <label>Примітки<input name="notes" /></label>
                  </>
                )}

                <button disabled={busy}>Створити</button>
              </form>
            </section>

            <section className="panel">
              <h2>Зареєстровані записи ({rows.length})</h2>

              {rows.length === 0 && <p>Записів поки немає.</p>}

              {rows.map(r => (
                <div className="data-row" key={r.id}>
                  <div>
                    <strong>{r.name ?? (
                      containers.find(c => c.id === r.containerId)?.name
                      ?? r.id
                    )}</strong>
                    <small>{r.serialNumber ?? r.material ?? r.id}</small>
                    {r.status && (
                      <span className={`status ${r.status}`}>
                        {r.status}
                      </span>
                    )}
                  </div>

                  {page === 'tests' && (
                    <div className="actions">
                      {r.status === 'Planned' && (
                        <button disabled={busy}
                          onClick={() => lifecycle(r.id, 'start')}>
                          Почати
                        </button>
                      )}

                      {r.status === 'Running' && (
                        <>
                          <button disabled={busy}
                            onClick={() => lifecycle(r.id, 'finish')}>
                            Завершити
                          </button>
                          <button disabled={busy} className="secondary"
                            onClick={() => lifecycle(r.id, 'cancel')}>
                            Скасувати
                          </button>
                        </>
                      )}

                      <button disabled={busy} className="secondary"
                        onClick={() => inspect(`/tests/${r.id}/summary`)}>
                        Підсумок
                      </button>

                      <button disabled={busy} className="secondary"
                        onClick={() => inspect(
                          `/measurements/test/${r.id}`)}>
                        Телеметрія
                      </button>

                      <button disabled={busy} className="secondary"
                        onClick={() => inspect(
                          `/tests/${r.id}/report?useLlm=true`)}>
                        AI-звіт
                      </button>

                      {user.role === 'Admin' &&
                        r.status === 'Passed' &&
                        r.previousTestId && (
                          <button disabled={busy}
                            onClick={() => lifecycle(r.id, 'approve-retest')}>
                            Підтвердити
                          </button>
                        )}
                    </div>
                  )}
                </div>
              ))}
            </section>
          </>
        )}

        {details !== null && (
          <section className="panel">
            <div className="panel-header">
              <h2>Результат запиту</h2>
              <button className="secondary"
                onClick={() => setDetails(null)}>Закрити</button>
            </div>
            <pre>{JSON.stringify(details, null, 2)}</pre>
          </section>
        )}

        <footer>LeakGuard / Laboratory work 05 / NURE</footer>
      </main>
    </div>
  )
}

export default App
