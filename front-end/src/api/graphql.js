
import { createClient } from 'graphql-ws'

const API_BASE_URL = (import.meta.env.VITE_API_URL ?? '').replace(/\/+$/, '')

export const GRAPHQL_HTTP_URL = `${API_BASE_URL}/graphql`

const GRAPHQL_WS_URL = (() => {
  const url = new URL(GRAPHQL_HTTP_URL, window.location.origin)
  url.protocol = url.protocol === 'https:' ? 'wss:' : 'ws:'
  return url.toString()
})()

// Cliente genérico para executar Queries e Mutations.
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
  } catch (error) {
    throw new Error(`Não foi possível conectar ao GraphQL: ${error.message}`)
  }

  let result

  try {
    result = await response.json()
  }
  catch {
    throw new Error(`Resposta inválida do servidor GraphQL (HTTP ${response.status}).`)
  }

  if (!response.ok) {
    throw new Error(`Erro HTTP ${response.status}`)
  }

  if (result.errors?.length) {
    throw new Error(result.errors.map((e) => e.message).join('; '))
  }

  if (!result.data) {
    throw new Error('O servidor GraphQL não retornou dados.')
  }

  return result.data
}

// Query: consulta produtos disponíveis no MS Estoque.
export async function getCatalogo() {
  const query = `
    query ProdutosDisponiveis {
      produtosDisponiveis {
        id
        descricao
        quantidadeDisponivel
        preco
      }
    }
  `

  const data = await graphqlRequest(query)

  return Array.isArray(data.produtosDisponiveis)
    ? data.produtosDisponiveis
    : []
}

// Mutation: cria um pedido no MS Principal.
export async function criarPedido(pedido) {
  const query = `
    mutation CriarPedido($input: PedidoRequestInput!) {
      criarPedido(input: $input) {
        mensagem
        pedidoId
        totalValue
      }
    }
  `

  const data = await graphqlRequest(query, {
    input: pedido,
  })

  return data.criarPedido
}


// Mutation: registra ou atualiza o interesse em promoções.
export async function registrarInteresse(interesse) {
  const query = `
    mutation RegistrarInteresse($input: InteressePromocaoRequestInput!) {
      registrarInteresse(input: $input) {
        mensagem
        email
        categorias
      }
    }
  `

  const data = await graphqlRequest(query, {
    input: interesse,
  })

  return data.registrarInteresse
}

// Mutation: cancela o interesse em promoções.
export async function cancelarInteresse(email) {
  const query = `
    mutation CancelarInteresse($email: String!) {
      cancelarInteresse(email: $email) {
        mensagem
        email
        categorias
      }
    }
  `

  const data = await graphqlRequest(query, {
    email,
  })

  return data.cancelarInteresse
}

let connectionStatus = 'idle'
const connectionListeners = new Set()

function notifyConnectionStatus(status) {
  connectionStatus = status

  connectionListeners.forEach((listener) => {
    listener(status)
  })
}

// Permite que os componentes acompanhem o estado da conexão WebSocket.
export function onGraphQLConnectionChange(listener) {
  connectionListeners.add(listener)
  listener(connectionStatus)

  return () => {
    connectionListeners.delete(listener)
  }
}

export const graphqlSubscriptionClient = createClient({
  url: GRAPHQL_WS_URL,
  retryAttempts: 5,
  shouldRetry: () => true,

  on: {
    connecting: () => notifyConnectionStatus('connecting'),
    opened: () => notifyConnectionStatus('connecting'),
    connected: () => notifyConnectionStatus('open'),
    closed: () => notifyConnectionStatus('error'),
    error: () => notifyConnectionStatus('error'),
  },
})
