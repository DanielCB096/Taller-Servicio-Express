import { useEffect, useState } from 'react';

const ESTADOS = [
  { id: 'recibido', label: 'Recibido', color: '#1976d2' },
  { id: 'diagnostico', label: 'Diagnóstico', color: '#7b1fa2' },
  { id: 'esperando_refaccion', label: 'Esperando refacción', color: '#f57c00' },
  { id: 'esperando_aprobacion', label: 'Esperando aprobación', color: '#b54708' },
  { id: 'listo', label: 'Listo', color: '#2e7d32' },
  { id: 'rechazado', label: 'Rechazado', color: '#b42318' },
  { id: 'entregado', label: 'Entregado', color: '#616161' },
];

const SIGUIENTES = {
  recibido: ['diagnostico'],
  diagnostico: ['esperando_refaccion', 'listo'],
  esperando_refaccion: ['diagnostico', 'listo'],
  esperando_aprobacion: [],
  listo: ['entregado', 'esperando_refaccion'],
  rechazado: ['entregado'],
  entregado: [],
  cancelado: [],
};

const METODOS = [
  { id: 'efectivo', label: 'Efectivo' },
  { id: 'transferencia', label: 'Transferencia' },
  { id: 'tarjeta', label: 'Tarjeta' },
  { id: 'otro', label: 'Otro' },
];

const VISTAS = [
  { id: 'tablero', label: 'Tablero' },
  { id: 'ordenes', label: 'Órdenes' },
  { id: 'clientes', label: 'Clientes' },
  { id: 'corte', label: 'Corte' },
  { id: 'ajustes', label: 'Ajustes' },
];

function hoyISO() {
  const d = new Date();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${d.getFullYear()}-${m}-${day}`;
}

async function api(path, options = {}) {
  const response = await fetch(`/api${path}`, {
    headers: { 'Content-Type': 'application/json' },
    ...options,
  });
  if (!response.ok) {
    let message = `Error ${response.status}`;
    try {
      const body = await response.json();
      message = body.error || body.title || message;
    } catch {
      /* sin cuerpo */
    }
    throw new Error(message);
  }
  if (response.status === 204) return null;
  return response.json();
}

function dinero(centavos) {
  return new Intl.NumberFormat('es-MX', {
    style: 'currency',
    currency: 'MXN',
    minimumFractionDigits: 2,
  }).format((centavos || 0) / 100);
}

function aCentavos(texto) {
  if (texto === null || texto === undefined || String(texto).trim() === '') return 0;
  const numero = Number(String(texto).replace(',', '.'));
  if (!Number.isFinite(numero) || numero < 0) return null;
  return Math.round(numero * 100);
}

function fechaCorta(valor) {
  if (!valor) return '';
  const soloFecha = valor.slice(0, 10);
  const [y, m, d] = soloFecha.split('-').map(Number);
  return new Date(y, m - 1, d).toLocaleDateString('es-MX', { day: 'numeric', month: 'short' });
}

function fechaLocalInput() {
  const d = new Date();
  d.setMinutes(d.getMinutes() - d.getTimezoneOffset());
  return d.toISOString().slice(0, 16);
}

function fechaHora(valor) {
  if (!valor) return '';
  const d = new Date(valor);
  if (Number.isNaN(d.getTime())) return valor;
  return d.toLocaleString('es-MX', {
    day: 'numeric',
    month: 'short',
    hour: '2-digit',
    minute: '2-digit',
  });
}

function etiquetaEvento(tipo) {
  const etiquetas = {
    recibido: 'Recibido',
    actualizado: 'Actualizado',
    estado: 'Estado',
    pago: 'Pago',
    cotizacion: 'Cotización',
    aprobacion_pendiente: 'Aprobación pendiente',
    cotizacion_enviada: 'Cotización enviada',
    cotizacion_aprobada: 'Cotización aprobada',
    cotizacion_rechazada: 'Cotización rechazada',
  };
  return etiquetas[tipo] || tipo;
}

function estadoInfo(id) {
  return ESTADOS.find((e) => e.id === id) || { label: id, color: '#616161' };
}

export default function App() {
  const [vista, setVista] = useState('tablero');
  const [board, setBoard] = useState([]);
  const [ordenes, setOrdenes] = useState([]);
  const [clientes, setClientes] = useState([]);
  const [resumen, setResumen] = useState(null);
  const [health, setHealth] = useState(null);
  const [license, setLicense] = useState(null);
  const [fechaCorte, setFechaCorte] = useState(hoyISO());
  const [busqueda, setBusqueda] = useState('');
  const [filtroEstado, setFiltroEstado] = useState('');
  const [detalle, setDetalle] = useState(null);
  const [nueva, setNueva] = useState(false);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState('');
  const [aviso, setAviso] = useState('');

  useEffect(() => {
    cargarTablero();
    api('/health').then(setHealth).catch(() => {});
    api('/license').then(setLicense).catch(() => {});
  }, []);

  useEffect(() => {
    if (vista === 'ordenes') {
      const timer = setTimeout(() => cargarOrdenes(), 250);
      return () => clearTimeout(timer);
    }
    if (vista === 'clientes') {
      const timer = setTimeout(() => cargarClientes(), 250);
      return () => clearTimeout(timer);
    }
    if (vista === 'corte') cargarCorte();
    return undefined;
  }, [vista, busqueda, filtroEstado, fechaCorte]);

  useEffect(() => {
    if (!aviso) return undefined;
    const timer = setTimeout(() => setAviso(''), 3500);
    return () => clearTimeout(timer);
  }, [aviso]);

  useEffect(() => {
    function onKey(event) {
      if (event.key === 'Escape') {
        setDetalle(null);
        setNueva(false);
      }
    }
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  async function cargarTablero() {
    try {
      setBoard(await api('/board'));
    } catch (err) {
      setError(err.message);
    }
  }

  async function cargarOrdenes() {
    setCargando(true);
    try {
      const params = new URLSearchParams();
      if (busqueda.trim()) params.set('q', busqueda.trim());
      if (filtroEstado) params.set('status', filtroEstado);
      setOrdenes(await api(`/orders?${params.toString()}`));
    } catch (err) {
      setError(err.message);
    } finally {
      setCargando(false);
    }
  }

  async function cargarClientes() {
    setCargando(true);
    try {
      const params = new URLSearchParams();
      if (busqueda.trim()) params.set('q', busqueda.trim());
      setClientes(await api(`/customers?${params.toString()}`));
    } catch (err) {
      setError(err.message);
    } finally {
      setCargando(false);
    }
  }

  async function cargarCorte() {
    setCargando(true);
    try {
      setResumen(await api(`/summary?date=${fechaCorte}`));
    } catch (err) {
      setError(err.message);
    } finally {
      setCargando(false);
    }
  }

  async function refrescar() {
    await cargarTablero();
    if (vista === 'ordenes') await cargarOrdenes();
    if (vista === 'clientes') await cargarClientes();
    if (vista === 'corte') await cargarCorte();
    try {
      setHealth(await api('/health'));
    } catch {
      /* salud no crítica */
    }
    try {
      setLicense(await api('/license'));
    } catch {
      /* licencia no crítica */
    }
  }

  async function importarLicencia(content) {
    const info = await api('/license', {
      method: 'POST',
      body: JSON.stringify({ content }),
    });
    setLicense(info);
    setAviso('Licencia importada');
  }

  async function abrirOrden(id) {
    try {
      setDetalle(await api(`/orders/${id}`));
    } catch (err) {
      setError(err.message);
    }
  }

  function cambiarVista(id) {
    setVista(id);
    setError('');
    if (id !== 'ordenes' && id !== 'clientes') setBusqueda('');
    if (id !== 'ordenes') setFiltroEstado('');
  }

  function verCliente(cliente) {
    setBusqueda(cliente.phone);
    setVista('ordenes');
    setFiltroEstado('');
  }

  return (
    <div className="app">
      <header className="topbar">
        <div className="brand">
          <span className="mark" aria-hidden="true">T</span>
          <div>
            <h1>Taller &amp; Servicio Express</h1>
            <p>Órdenes, anticipos y avisos por WhatsApp</p>
          </div>
        </div>
        <nav className="tabs" aria-label="Secciones">
          {VISTAS.map((v) => (
            <button
              key={v.id}
              type="button"
              className={vista === v.id ? 'tab active' : 'tab'}
              onClick={() => cambiarVista(v.id)}
            >
              {v.label}
            </button>
          ))}
        </nav>
        <button type="button" className="btn primary" onClick={() => setNueva(true)}>
          + Nueva orden
        </button>
      </header>

      {license?.status?.showWarning && (
        <div className="license-banner" role="status">
          <span><strong>{license.status.title}:</strong> {license.status.detail}</span>
          <button type="button" className="btn" onClick={() => cambiarVista('ajustes')}>Ver licencia</button>
        </div>
      )}

      {error && (
        <div className="banner error" role="alert">
          {error}
          <button type="button" onClick={() => setError('')} aria-label="Cerrar">×</button>
        </div>
      )}
      {aviso && <div className="banner ok" role="status">{aviso}</div>}

      <main className="content">
        {vista === 'tablero' && (
          <Tablero board={board} onAbrir={abrirOrden} />
        )}
        {vista === 'ordenes' && (
          <Ordenes
            ordenes={ordenes}
            busqueda={busqueda}
            setBusqueda={setBusqueda}
            filtroEstado={filtroEstado}
            setFiltroEstado={setFiltroEstado}
            cargando={cargando}
            onAbrir={abrirOrden}
          />
        )}
        {vista === 'clientes' && (
          <Clientes
            clientes={clientes}
            busqueda={busqueda}
            setBusqueda={setBusqueda}
            cargando={cargando}
            onVer={verCliente}
          />
        )}
        {vista === 'corte' && (
          <Corte
            resumen={resumen}
            fecha={fechaCorte}
            setFecha={setFechaCorte}
            health={health}
            onBackup={async () => {
              try {
                const info = await api('/backup', { method: 'POST' });
                setAviso(`Copia creada: ${info.path}`);
                await refrescar();
              } catch (err) {
                setError(err.message);
              }
            }}
          />
        )}
        {vista === 'ajustes' && (
          <Ajustes
            health={health}
            license={license}
            onImport={importarLicencia}
            onBackup={async () => {
              try {
                const info = await api('/backup', { method: 'POST' });
                setAviso(`Copia creada: ${info.path}`);
                await refrescar();
              } catch (err) {
                setError(err.message);
              }
            }}
          />
        )}
      </main>

      {detalle && (
        <OrdenDetalle
          detalle={detalle}
          onClose={() => setDetalle(null)}
          onCambio={(actualizado) => {
            setDetalle(actualizado);
            refrescar();
          }}
          onAviso={setAviso}
        />
      )}

      {nueva && (
        <NuevaOrden
          onClose={() => setNueva(false)}
          onCreada={async (creada) => {
            setNueva(false);
            setAviso(`Orden ${creada.summary.folio} creada`);
            setDetalle(creada);
            await refrescar();
          }}
        />
      )}
    </div>
  );
}

function Tablero({ board, onAbrir }) {
  return (
    <div className="board" aria-label="Tablero de órdenes">
      {ESTADOS.map((estado) => {
        const items = board.filter((o) => o.status === estado.id);
        return (
          <section className="column" key={estado.id}>
            <h2 style={{ borderColor: estado.color }}>
              {estado.label}
              <span>{items.length}</span>
            </h2>
            {items.length === 0 && <p className="empty">Sin órdenes</p>}
            {items.map((o) => (
              <button type="button" className="card" key={o.id} onClick={() => onAbrir(o.id)}>
                <div className="card-top">
                  <strong>{o.folio}</strong>
                  <span className="pill" style={{ background: `${estado.color}18`, color: estado.color }}>
                    {estado.label}
                  </span>
                </div>
                <p className="device">{o.device}</p>
                <p className="customer">{o.customerName} · {o.phone}</p>
                <div className="card-bottom">
                  <span>{o.promisedDate ? `Para ${fechaCorta(o.promisedDate)}` : 'Sin fecha'}</span>
                  {o.balanceCents > 0 && <span className="balance">{dinero(o.balanceCents)}</span>}
                </div>
              </button>
            ))}
          </section>
        );
      })}
    </div>
  );
}

function Ordenes({ ordenes, busqueda, setBusqueda, filtroEstado, setFiltroEstado, cargando, onAbrir }) {
  return (
    <section className="panel">
      <div className="toolbar">
        <input
          type="search"
          placeholder="Buscar folio, cliente, teléfono o equipo"
          value={busqueda}
          onChange={(e) => setBusqueda(e.target.value)}
          aria-label="Buscar órdenes"
        />
        <select value={filtroEstado} onChange={(e) => setFiltroEstado(e.target.value)} aria-label="Filtrar por estado">
          <option value="">Todos los estados</option>
          {ESTADOS.map((e) => <option key={e.id} value={e.id}>{e.label}</option>)}
        </select>
      </div>

      {cargando && <p className="muted">Cargando…</p>}
      {!cargando && ordenes.length === 0 && <p className="empty">No hay órdenes que coincidan.</p>}

      {ordenes.length > 0 && (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Folio</th>
                <th>Cliente</th>
                <th>Equipo</th>
                <th>Estado</th>
                <th>Total</th>
                <th>Saldo</th>
                <th>Promesa</th>
              </tr>
            </thead>
            <tbody>
              {ordenes.map((o) => {
                const info = estadoInfo(o.status);
                return (
                  <tr key={o.id} onClick={() => onAbrir(o.id)} tabIndex={0} onKeyDown={(e) => e.key === 'Enter' && onAbrir(o.id)}>
                    <td><strong>{o.folio}</strong></td>
                    <td>{o.customerName}<br /><small>{o.phone}</small></td>
                    <td>{o.device}</td>
                    <td><span className="pill" style={{ background: `${info.color}18`, color: info.color }}>{info.label}</span></td>
                    <td>{dinero(o.totalCents)}</td>
                    <td className={o.balanceCents > 0 ? 'balance' : 'muted'}>{dinero(o.balanceCents)}</td>
                    <td>{o.promisedDate ? fechaCorta(o.promisedDate) : '—'}</td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}

function Clientes({ clientes, busqueda, setBusqueda, cargando, onVer }) {
  return (
    <section className="panel">
      <div className="toolbar">
        <input
          type="search"
          placeholder="Buscar por nombre o teléfono"
          value={busqueda}
          onChange={(e) => setBusqueda(e.target.value)}
          aria-label="Buscar clientes"
        />
      </div>
      {cargando && <p className="muted">Cargando…</p>}
      {!cargando && clientes.length === 0 && <p className="empty">Todavía no hay clientes.</p>}
      <div className="customer-list">
        {clientes.map((c) => (
          <div className="customer" key={c.id}>
            <div>
              <strong>{c.name}</strong>
              <p className="muted">{c.phone}</p>
            </div>
            <div className="customer-meta">
              <span>{c.orderCount} órdenes</span>
              {c.pendingCents > 0 && <span className="balance">{dinero(c.pendingCents)} pendiente</span>}
            </div>
            <button type="button" className="btn ghost" onClick={() => onVer(c)}>Ver órdenes</button>
          </div>
        ))}
      </div>
    </section>
  );
}

function Corte({ resumen, fecha, setFecha, health, onBackup }) {
  return (
    <section className="panel">
      <div className="toolbar">
        <label className="field inline">
          <span>Día del corte</span>
          <input type="date" value={fecha} onChange={(e) => setFecha(e.target.value)} />
        </label>
        <button type="button" className="btn" onClick={onBackup}>Respaldar ahora</button>
      </div>

      {resumen && (
        <>
          <div className="stats">
            <article className="stat"><span>Recibidas</span><strong>{resumen.receivedCount}</strong></article>
            <article className="stat"><span>Entregadas</span><strong>{resumen.deliveredCount}</strong></article>
            <article className="stat"><span>Cobrado</span><strong>{dinero(resumen.collectedCents)}</strong></article>
            <article className="stat"><span>Por cobrar</span><strong>{dinero(resumen.pendingCents)}</strong></article>
          </div>

          <h3>Pagos del día</h3>
          {resumen.payments.length === 0 && <p className="empty">Sin pagos registrados.</p>}
          {resumen.payments.length > 0 && (
            <ul className="simple-list">
              {resumen.payments.map((p) => (
                <li key={p.method}>
                  <span>{p.method} <small>({p.count})</small></span>
                  <strong>{dinero(p.amountCents)}</strong>
                </li>
              ))}
            </ul>
          )}

          <h3>Órdenes activas por estado</h3>
          <div className="status-counts">
            {ESTADOS.filter((e) => e.id !== 'entregado').map((e) => (
              <span key={e.id} className="pill" style={{ background: `${e.color}18`, color: e.color }}>
                {e.label}: {resumen.statusCounts[e.id] || 0}
              </span>
            ))}
          </div>
        </>
      )}

      {health?.lastBackup && (
        <p className="muted small">Última copia: {fechaHora(health.lastBackup.createdAt)} · {health.lastBackup.path}</p>
      )}
    </section>
  );
}

function Ajustes({ health, license, onBackup, onImport }) {
  const [content, setContent] = useState('');
  const [error, setError] = useState('');
  const [ocupado, setOcupado] = useState(false);
  const status = license?.status;

  async function importar(event) {
    event.preventDefault();
    setError('');
    if (!content.trim()) {
      setError('Pega el contenido de la licencia.');
      return;
    }
    setOcupado(true);
    try {
      await onImport(content.trim());
      setContent('');
    } catch (err) {
      setError(err.message);
    } finally {
      setOcupado(false);
    }
  }

  return (
    <section className="panel">
      <h2>Ajustes</h2>
      <div className="settings-grid">
        <article className="license-card">
          <h3>Licencia</h3>
          {status ? (
            <>
              <span className={`pill license-${String(status.level).toLowerCase()}`}>{status.title}</span>
              <p className="muted">{status.detail}</p>
              {status.hasLicense && (
                <p className="muted small">
                  {status.customer} · {status.licenseId}
                  {status.supportUntil ? ` · soporte hasta ${status.supportUntil}` : ''}
                </p>
              )}
              <p className="muted small">
                Archivo: <code>{license.licensePath}</code>
                {license.licenseFileExists ? '' : ' (sin licencia)'}
              </p>
              {!license.publicKeyConfigured && (
                <p className="notice">No se encontró la llave pública de Taller.</p>
              )}
            </>
          ) : (
            <p className="muted">Cargando estado de licencia…</p>
          )}

          <form className="license-form" onSubmit={importar}>
            <label className="field full">
              <span>Importar licencia (.sml)</span>
              <textarea
                rows="4"
                value={content}
                onChange={(e) => setContent(e.target.value)}
                placeholder="Pega aquí el contenido del archivo de licencia"
              />
            </label>
            {error && <p className="form-error" role="alert">{error}</p>}
            <button type="submit" className="btn primary" disabled={ocupado}>Importar licencia</button>
          </form>
        </article>

        <article>
          <h3>Datos</h3>
          <p className="muted">Base local: <code>{health?.databasePath || '—'}</code></p>
          <p className="muted">Órdenes activas: {health?.activeOrders ?? '—'} · Clientes: {health?.customers ?? '—'}</p>
          <button type="button" className="btn primary" onClick={onBackup}>Crear copia de seguridad</button>
        </article>

        <article>
          <h3>Respaldo</h3>
          {health?.lastBackup ? (
            <>
              <p className="muted">Última copia: {fechaHora(health.lastBackup.createdAt)}</p>
              <p className="muted small">{health.lastBackup.path}</p>
            </>
          ) : (
            <p className="muted">Aún no hay copias. Crea una antes del primer día de operación.</p>
          )}
        </article>

        <article>
          <h3>Privacidad</h3>
          <p className="muted">Los datos viven en esta computadora. No hay nube ni cuentas. Si se pierde el equipo, solo el respaldo externo recupera la información.</p>
        </article>

        <article>
          <h3>Versión</h3>
          <p className="muted">{health?.version || '—'} · MVP de piloto</p>
          <p className="muted small">Sin CFDI, inventario avanzado ni app móvil.</p>
        </article>
      </div>
    </section>
  );
}

function OrdenDetalle({ detalle, onClose, onCambio, onAviso }) {
  const o = detalle.summary;
  const info = estadoInfo(o.status);
  const [form, setForm] = useState({
    device: detalle.summary.device,
    accessories: detalle.accessories,
    issue: detalle.issue,
    diagnosis: detalle.diagnosis,
    total: (o.totalCents / 100).toString(),
    promisedDate: o.promisedDate || '',
    technician: o.technician || '',
  });
  const [pago, setPago] = useState({ monto: '', metodo: 'efectivo' });
  const [decisionOpen, setDecisionOpen] = useState(false);
  const [error, setError] = useState('');
  const [ocupado, setOcupado] = useState(false);

  useEffect(() => {
    setForm({
      device: o.device,
      accessories: detalle.accessories,
      issue: detalle.issue,
      diagnosis: detalle.diagnosis,
      total: (o.totalCents / 100).toString(),
      promisedDate: o.promisedDate || '',
      technician: o.technician || '',
    });
  }, [detalle]);

  async function guardar(event) {
    event.preventDefault();
    setError('');
    const total = aCentavos(form.total);
    if (total === null) {
      setError('El total no es válido.');
      return;
    }
    setOcupado(true);
    try {
      const actualizado = await api(`/orders/${o.id}`, {
        method: 'PUT',
        body: JSON.stringify({
          device: form.device,
          accessories: form.accessories,
          issue: form.issue,
          diagnosis: form.diagnosis,
          totalCents: total,
          promisedDate: form.promisedDate || null,
          technician: form.technician,
        }),
      });
      onCambio(actualizado);
      onAviso(actualizado.summary.status === 'esperando_aprobacion'
        ? 'Se requiere aprobación del cliente'
        : 'Orden actualizada');
    } catch (err) {
      setError(err.message);
    } finally {
      setOcupado(false);
    }
  }

  async function cambiarEstado(status) {
    setError('');
    setOcupado(true);
    try {
      const actualizado = await api(`/orders/${o.id}/status`, {
        method: 'POST',
        body: JSON.stringify({ status, note: '' }),
      });
      onCambio(actualizado);
      onAviso(`Estado: ${estadoInfo(status).label}`);
    } catch (err) {
      setError(err.message);
    } finally {
      setOcupado(false);
    }
  }

  async function cobrar(event) {
    event.preventDefault();
    setError('');
    const monto = aCentavos(pago.monto);
    if (!monto) {
      setError('Ingresa un monto mayor a cero.');
      return;
    }
    setOcupado(true);
    try {
      const actualizado = await api(`/orders/${o.id}/payments`, {
        method: 'POST',
        body: JSON.stringify({ amountCents: monto, method: pago.metodo }),
      });
      onCambio(actualizado);
      setPago({ monto: '', metodo: pago.metodo });
      onAviso('Pago registrado');
    } catch (err) {
      setError(err.message);
    } finally {
      setOcupado(false);
    }
  }

  async function whatsapp() {
    setError('');
    const ventana = window.open('', '_blank');
    try {
      const data = await api(`/orders/${o.id}/whatsapp`);
      if (o.status === 'esperando_aprobacion') {
        const actualizado = await api(`/orders/${o.id}/quote/sent`, {
          method: 'POST',
          body: JSON.stringify({ text: data.text }),
        });
        onCambio(actualizado);
      }
      if (ventana) ventana.location.href = data.url;
      else window.location.href = data.url;
    } catch (err) {
      if (ventana) ventana.close();
      setError(err.message);
    }
  }

  return (
    <div className="overlay" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <aside className="drawer" role="dialog" aria-modal="true" aria-labelledby="orden-title">
        <div className="drawer-head">
          <div>
            <h2 id="orden-title">{o.folio}</h2>
            <span className="pill" style={{ background: `${info.color}18`, color: info.color }}>{info.label}</span>
          </div>
          <button type="button" className="btn ghost" onClick={onClose} aria-label="Cerrar">×</button>
        </div>

        <p className="muted">{o.customerName} · {o.phone} · {fechaHora(o.createdAt)}</p>

        <div className="money-row">
          <div><span className="muted">Total</span><strong>{dinero(o.totalCents)}</strong></div>
          <div><span className="muted">Pagado</span><strong>{dinero(o.paidCents)}</strong></div>
          <div><span className="muted">Saldo</span><strong className={o.balanceCents > 0 ? 'balance' : ''}>{dinero(o.balanceCents)}</strong></div>
          <div><span className="muted">Cuota diagnóstico</span><strong>{dinero(o.diagnosisFeeCents)}</strong></div>
        </div>

        <div className="actions-row">
          <button type="button" className="btn" onClick={whatsapp}>
            {o.status === 'esperando_aprobacion' ? 'Enviar cotización por WhatsApp' : 'Avisar por WhatsApp'}
          </button>
          <a className="btn" href={`/api/orders/${o.id}/ticket`} target="_blank" rel="noreferrer">Ticket</a>
        </div>

        {o.status === 'esperando_aprobacion' && detalle.currentQuote && (
          <section className="approval">
            <div className="approval-head">
              <h3>Aprobación pendiente</h3>
              <span className="pill">v{detalle.currentQuote.version}</span>
            </div>
            <p>
              Antes <strong>{dinero(o.estimateCents)}</strong> → ahora <strong>{dinero(o.totalCents)}</strong>
            </p>
            <p className="muted">
              Si el cliente rechaza, se cobra solo el diagnóstico de {dinero(o.diagnosisFeeCents)}.
            </p>
            {detalle.currentQuote.sentAt && (
              <p className="muted small">Enviada: {fechaHora(detalle.currentQuote.sentAt)}</p>
            )}
            <div className="actions-row">
              <button type="button" className="btn primary" onClick={() => setDecisionOpen(true)} disabled={ocupado}>
                Registrar respuesta
              </button>
            </div>
          </section>
        )}

        {detalle.currentQuote && o.status !== 'esperando_aprobacion' && (
          <p className="muted small">
            Cotización v{detalle.currentQuote.version}: {detalle.currentQuote.decision} · {dinero(detalle.currentQuote.totalCents)}
            {detalle.currentQuote.decidedAt ? ` · ${fechaHora(detalle.currentQuote.decidedAt)}` : ''}
          </p>
        )}

        {o.status === 'rechazado' && (
          <p className="notice">
            El cliente rechazó la reparación. Se cobra solo el diagnóstico de {dinero(o.diagnosisFeeCents)}.
          </p>
        )}

        <div className="status-actions">
          {SIGUIENTES[o.status]?.map((status) => (
            <button key={status} type="button" className="btn" disabled={ocupado} onClick={() => cambiarEstado(status)}>
              → {estadoInfo(status).label}
            </button>
          ))}
        </div>

        {error && <p className="form-error" role="alert">{error}</p>}

        <form className="form-grid" onSubmit={guardar}>
          <label className="field"><span>Equipo</span>
            <input value={form.device} onChange={(e) => setForm({ ...form, device: e.target.value })} />
          </label>
          <label className="field"><span>Accesorios</span>
            <input value={form.accessories} onChange={(e) => setForm({ ...form, accessories: e.target.value })} />
          </label>
          <label className="field full"><span>Falla reportada</span>
            <textarea rows="2" value={form.issue} onChange={(e) => setForm({ ...form, issue: e.target.value })} />
          </label>
          <label className="field full"><span>Diagnóstico</span>
            <textarea rows="3" value={form.diagnosis} onChange={(e) => setForm({ ...form, diagnosis: e.target.value })} />
          </label>
          <label className="field"><span>Total (MXN)</span>
            <input inputMode="decimal" value={form.total} onChange={(e) => setForm({ ...form, total: e.target.value })} />
          </label>
          <label className="field"><span>Fecha promesa</span>
            <input type="date" value={form.promisedDate} onChange={(e) => setForm({ ...form, promisedDate: e.target.value })} />
          </label>
          <label className="field"><span>Técnico</span>
            <input value={form.technician} onChange={(e) => setForm({ ...form, technician: e.target.value })} />
          </label>
          <div className="field full actions-row">
            <button type="submit" className="btn primary" disabled={ocupado}>Guardar cambios</button>
          </div>
        </form>

        <h3>Pagos</h3>
        {detalle.payments.length === 0 && <p className="muted">Sin pagos registrados.</p>}
        {detalle.payments.length > 0 && (
          <ul className="simple-list">
            {detalle.payments.map((p) => (
              <li key={p.id}>
                <span>{p.kind} · {p.method} <small>{fechaHora(p.createdAt)}</small></span>
                <strong>{dinero(p.amountCents)}</strong>
              </li>
            ))}
          </ul>
        )}

        {detalle.refunds?.length > 0 && (
          <>
            <h3>Devoluciones</h3>
            <ul className="simple-list">
              {detalle.refunds.map((r) => (
                <li key={r.id}>
                  <span>devolución · {r.method} <small>{fechaHora(r.createdAt)}</small></span>
                  <strong>−{dinero(r.amountCents)}</strong>
                </li>
              ))}
            </ul>
          </>
        )}

        {o.status !== 'entregado' && o.status !== 'cancelado' && o.balanceCents > 0 && (
          <form className="pay-form" onSubmit={cobrar}>
            <label className="field"><span>Monto</span>
              <input inputMode="decimal" placeholder="0.00" value={pago.monto}
                onChange={(e) => setPago({ ...pago, monto: e.target.value })} />
            </label>
            <label className="field"><span>Método</span>
              <select value={pago.metodo} onChange={(e) => setPago({ ...pago, metodo: e.target.value })}>
                {METODOS.map((m) => <option key={m.id} value={m.id}>{m.label}</option>)}
              </select>
            </label>
            <button type="submit" className="btn primary" disabled={ocupado}>Registrar pago</button>
          </form>
        )}

        {decisionOpen && (
          <DecisionModal
            detalle={detalle}
            onClose={() => setDecisionOpen(false)}
            onDone={(actualizado) => {
              setDecisionOpen(false);
              onCambio(actualizado);
            }}
          />
        )}

        <h3>Historial</h3>
        <ul className="timeline">
          {detalle.events.map((e) => (
            <li key={e.id}>
              <strong>{etiquetaEvento(e.type)}</strong> <span>{e.detail}</span>
              <small>{fechaHora(e.createdAt)}</small>
            </li>
          ))}
        </ul>
      </aside>
    </div>
  );
}

function DecisionModal({ detalle, onClose, onDone }) {
  const o = detalle.summary;
  const [decision, setDecision] = useState('aprobada');
  const [channel, setChannel] = useState('whatsapp');
  const [responseText, setResponseText] = useState('');
  const [decidedAt, setDecidedAt] = useState(fechaLocalInput());
  const [capturedBy, setCapturedBy] = useState('Mostrador');
  const [evidencePath, setEvidencePath] = useState('');
  const [refundMethod, setRefundMethod] = useState('efectivo');
  const [error, setError] = useState('');
  const [ocupado, setOcupado] = useState(false);

  async function enviar(event) {
    event.preventDefault();
    setError('');
    if (!responseText.trim()) {
      setError('Escribe la respuesta del cliente.');
      return;
    }
    setOcupado(true);
    try {
      const actualizado = await api(`/orders/${o.id}/decision`, {
        method: 'POST',
        body: JSON.stringify({
          decision,
          channel,
          responseText,
          decidedAt,
          evidencePath,
          capturedBy,
          refundMethod: decision === 'rechazada' ? refundMethod : null,
        }),
      });
      onDone(actualizado);
    } catch (err) {
      setError(err.message);
    } finally {
      setOcupado(false);
    }
  }

  const total = detalle.currentQuote?.totalCents ?? o.totalCents;
  const diferencia = total - o.estimateCents;

  return (
    <div className="overlay" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className="modal small" role="dialog" aria-modal="true" aria-labelledby="decision-title">
        <div className="drawer-head">
          <h2 id="decision-title">Respuesta del cliente</h2>
          <button type="button" className="btn ghost" onClick={onClose} aria-label="Cerrar">×</button>
        </div>

        <p className="muted">
          {o.folio} · {o.customerName} · cotización {dinero(o.estimateCents)} → {dinero(total)}
          {diferencia > 0 ? ` (+${dinero(diferencia)})` : ''}
        </p>

        <form className="form-grid" onSubmit={enviar}>
          <div className="field full">
            <span>Decision</span>
            <div className="decision-toggle" role="group" aria-label="Decisión del cliente">
              <button type="button" className={decision === 'aprobada' ? 'active' : ''}
                onClick={() => setDecision('aprobada')}>Aprobó la reparación</button>
              <button type="button" className={decision === 'rechazada' ? 'active reject' : ''}
                onClick={() => setDecision('rechazada')}>Rechazó la reparación</button>
            </div>
          </div>

          <label className="field"><span>Canal</span>
            <select value={channel} onChange={(e) => setChannel(e.target.value)}>
              <option value="whatsapp">WhatsApp</option>
              <option value="llamada">Llamada</option>
              <option value="presencial">Presencial</option>
            </select>
          </label>

          <label className="field"><span>Fecha y hora de la respuesta</span>
            <input type="datetime-local" value={decidedAt} onChange={(e) => setDecidedAt(e.target.value)} />
          </label>

          <label className="field full"><span>Respuesta del cliente *</span>
            <textarea rows="3" required value={responseText}
              onChange={(e) => setResponseText(e.target.value)}
              placeholder="Ej: Sí, adelante / No, mejor no lo reparen" />
          </label>

          <label className="field"><span>Capturado por</span>
            <input value={capturedBy} onChange={(e) => setCapturedBy(e.target.value)} />
          </label>

          <label className="field"><span>Referencia de captura (opcional)</span>
            <input value={evidencePath} onChange={(e) => setEvidencePath(e.target.value)}
              placeholder="Ej: captura-whatsapp-ana.png" />
          </label>

          {decision === 'rechazada' && (
            <label className="field"><span>Método de devolución si sobra anticipo</span>
              <select value={refundMethod} onChange={(e) => setRefundMethod(e.target.value)}>
                {METODOS.map((m) => <option key={m.id} value={m.id}>{m.label}</option>)}
              </select>
            </label>
          )}

          {decision === 'rechazada' && (
            <p className="notice full">
              Al rechazar, el total se ajusta a la cuota de diagnóstico ({dinero(o.diagnosisFeeCents)}).
              Si el anticipo fue mayor, se registrará una devolución.
            </p>
          )}

          {error && <p className="form-error full" role="alert">{error}</p>}

          <div className="field full actions-row">
            <button type="submit" className="btn primary" disabled={ocupado}>Guardar decisión</button>
            <button type="button" className="btn" onClick={onClose} disabled={ocupado}>Cancelar</button>
          </div>
        </form>
      </div>
    </div>
  );
}

function NuevaOrden({ onClose, onCreada }) {
  const [form, setForm] = useState({
    customerName: '',
    phone: '',
    device: '',
    accessories: '',
    issue: '',
    estimate: '',
    deposit: '',
    diagnosisFee: '150',
    depositMethod: 'efectivo',
    promisedDate: '',
    technician: '',
  });
  const [error, setError] = useState('');
  const [ocupado, setOcupado] = useState(false);

  function set(campo, valor) {
    setForm((actual) => ({ ...actual, [campo]: valor }));
  }

  async function enviar(event) {
    event.preventDefault();
    setError('');
    const estimado = aCentavos(form.estimate);
    const anticipo = aCentavos(form.deposit || '0');
    const cuota = aCentavos(form.diagnosisFee || '0');
    if (estimado === null || anticipo === null || cuota === null) {
      setError('Revisa el precio estimado, el anticipo y la cuota de diagnóstico.');
      return;
    }
    setOcupado(true);
    try {
      const creada = await api('/orders', {
        method: 'POST',
        body: JSON.stringify({
          customerName: form.customerName,
          phone: form.phone,
          device: form.device,
          accessories: form.accessories,
          issue: form.issue,
          estimateCents: estimado,
          promisedDate: form.promisedDate || null,
          technician: form.technician,
          depositCents: anticipo,
          depositMethod: anticipo > 0 ? form.depositMethod : null,
          diagnosisFeeCents: cuota,
        }),
      });
      onCreada(creada);
    } catch (err) {
      setError(err.message);
    } finally {
      setOcupado(false);
    }
  }

  return (
    <div className="overlay" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className="modal" role="dialog" aria-modal="true" aria-labelledby="nueva-title">
        <div className="drawer-head">
          <h2 id="nueva-title">Nueva orden</h2>
          <button type="button" className="btn ghost" onClick={onClose} aria-label="Cerrar">×</button>
        </div>

        <form className="form-grid" onSubmit={enviar}>
          <label className="field"><span>Cliente *</span>
            <input autoFocus required value={form.customerName}
              onChange={(e) => set('customerName', e.target.value)} placeholder="Nombre" />
          </label>
          <label className="field"><span>WhatsApp *</span>
            <input required inputMode="tel" value={form.phone}
              onChange={(e) => set('phone', e.target.value)} placeholder="10 dígitos" />
          </label>
          <label className="field"><span>Equipo *</span>
            <input required value={form.device}
              onChange={(e) => set('device', e.target.value)} placeholder="iPhone 13, laptop…" />
          </label>
          <label className="field"><span>Accesorios</span>
            <input value={form.accessories}
              onChange={(e) => set('accessories', e.target.value)} placeholder="Funda, cargador…" />
          </label>
          <label className="field full"><span>Falla reportada *</span>
            <textarea required rows="3" value={form.issue}
              onChange={(e) => set('issue', e.target.value)} placeholder="Qué reporta el cliente" />
          </label>
          <label className="field"><span>Precio estimado (MXN)</span>
            <input inputMode="decimal" value={form.estimate}
              onChange={(e) => set('estimate', e.target.value)} placeholder="0.00" />
          </label>
          <label className="field"><span>Anticipo (MXN)</span>
            <input inputMode="decimal" value={form.deposit}
              onChange={(e) => set('deposit', e.target.value)} placeholder="0.00" />
          </label>
          <label className="field"><span>Cuota de diagnóstico (MXN)</span>
            <input inputMode="decimal" value={form.diagnosisFee}
              onChange={(e) => set('diagnosisFee', e.target.value)} placeholder="150.00" />
            <small className="muted">Se cobra solo si el cliente rechaza la reparación.</small>
          </label>
          <label className="field"><span>Método del anticipo</span>
            <select value={form.depositMethod} onChange={(e) => set('depositMethod', e.target.value)}>
              {METODOS.map((m) => <option key={m.id} value={m.id}>{m.label}</option>)}
            </select>
          </label>
          <label className="field"><span>Fecha promesa</span>
            <input type="date" value={form.promisedDate}
              onChange={(e) => set('promisedDate', e.target.value)} />
          </label>
          <label className="field"><span>Técnico</span>
            <input value={form.technician} onChange={(e) => set('technician', e.target.value)} />
          </label>

          {error && <p className="form-error full" role="alert">{error}</p>}

          <div className="field full actions-row">
            <button type="submit" className="btn primary" disabled={ocupado}>Crear orden</button>
            <button type="button" className="btn" onClick={onClose} disabled={ocupado}>Cancelar</button>
          </div>
        </form>
      </div>
    </div>
  );
}
