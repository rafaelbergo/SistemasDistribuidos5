
import { createClient } from 'graphql-ws'

export const GRAPHQL_HTTP_URL = `${import.meta.env.VITE_API_URL ?? ''}/graphql`

const GRAPHQL_WS_URL = (() => {
  const url = new URL(GRAPHQL_HTTP_URL, window.location.origin)
  url.protocol = url.protocol === 'https:' ? 'wss:' : 'ws:'
  return url.toString()
})()

export async function graphqlRequest(query, variables = {}) {
  let response

  try {
    response = await fetch(GRAPHQL_HTTP_URL, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({ query, variables }),
    })
  }
  catch (error) {
    throw new Error(`Não foi possível conectar ao GraphQL: ${error.message}`)
  }

  const result = await response.json()

  if (!response.ok || result.errors?.length) {
    const message = result.errors?.map((e) => e.message).join('; ')
      || `Erro HTTP ${response.status}`

    throw new Error(message)
  }

  return result.data
}

export const graphqlSubscriptionClient = createClient({
  url: GRAPHQL_WS_URL,
  retryAttempts: 5,
  shouldRetry: () => true,
})
