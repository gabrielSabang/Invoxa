const API_BASE = import.meta.env.VITE_API_URL || ''

async function getAuthHeaders() {
  const stored = localStorage.getItem('cortexnet-auth')
  if (!stored) return {}

  try {
    const { data } = JSON.parse(stored)
    const session = data?.session
    if (session?.access_token) {
      return { Authorization: `Bearer ${session.access_token}` }
    }
  } catch {
    return {}
  }
  return {}
}

export async function apiGet(path) {
  const headers = await getAuthHeaders()
  const res = await fetch(`${API_BASE}${path}`, { headers })
  if (!res.ok) throw new Error(`API error: ${res.status}`)
  return res.json()
}

export async function apiPost(path, body) {
  const headers = {
    'Content-Type': 'application/json',
    ...(await getAuthHeaders())
  }
  const res = await fetch(`${API_BASE}${path}`, {
    method: 'POST',
    headers,
    body: JSON.stringify(body)
  })
  if (!res.ok) throw new Error(`API error: ${res.status}`)
  return res.json()
}

export async function apiPut(path, body) {
  const headers = {
    'Content-Type': 'application/json',
    ...(await getAuthHeaders())
  }
  const res = await fetch(`${API_BASE}${path}`, {
    method: 'PUT',
    headers,
    body: body ? JSON.stringify(body) : undefined
  })
  if (!res.ok) throw new Error(`API error: ${res.status}`)
  return res.json()
}

export async function apiDelete(path) {
  const headers = await getAuthHeaders()
  const res = await fetch(`${API_BASE}${path}`, {
    method: 'DELETE',
    headers
  })
  if (!res.ok) throw new Error(`API error: ${res.status}`)
  return res.json()
}
