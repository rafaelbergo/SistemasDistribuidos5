
import {
  createContext,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react'

import { useCliente } from './ClienteContext'
import {
  graphqlSubscriptionClient,
  onGraphQLConnectionChange,
} from '../api/graphql'

import { reservarCheckout } from '../utils/checkout'

const PedidosContext = createContext(null)
const STORAGE_KEY = 'ecommerce.pedidos'

const SUBSCRIPTION_PEDIDO = `
  subscription PedidoStatusAlterado($clienteId: String!) {
    pedidoStatusAlterado(clienteId: $clienteId) {
      pedidoId
      status
      mensagem
      checkoutUrl
      timestamp
    }
  }
`

function loadInitial() {
  try {
    const raw = localStorage.getItem(STORAGE_KEY)
    const parsed = raw ? JSON.parse(raw) : []
    return Array.isArray(parsed) ? parsed : []
  } catch {
    return []
  }
}

export function PedidosProvider({ children }) {
  const [pedidos, setPedidos] = useState(loadInitial)

  const [received, setReceived] = useState({
    clienteId: null,
    events: [],
  })

  const [status, setStatus] = useState('idle')

  const { clienteId } = useCliente()

  const abas = useRef(new Map())

  // Mantém uma Subscription ativa para o cliente atual.
  useEffect(() => {
    if (!clienteId) {
      setStatus('idle')
      setReceived({
        clienteId: null,
        events: [],
      })
      return undefined
    }

    // Limpa os eventos do cliente anterior.
    setReceived({
      clienteId,
      events: [],
    })

    // Acompanha o estado global da conexão WebSocket.
    const unsubscribeStatus = onGraphQLConnectionChange(setStatus)

    // Assina os eventos de status dos pedidos deste cliente.
    const dispose = graphqlSubscriptionClient.subscribe(
      {
        query: SUBSCRIPTION_PEDIDO,
        variables: {
          clienteId,
        },
      },
      {
        next: ({ data, errors }) => {
          if (errors?.length) {
            console.error(
              '[GraphQL] Erro na Subscription de pedidos:',
              errors,
            )
            setStatus('error')
            return
          }

          const evento = data?.pedidoStatusAlterado

          if (!evento) return

          setReceived((prev) => {
            const eventosAnteriores =
              prev.clienteId === clienteId ? prev.events : []

            return {
              clienteId,
              events: [
                ...eventosAnteriores,
                {
                  ...evento,
                  receivedAt: new Date().toISOString(),
                },
              ],
            }
          })
        },

        error: (error) => {
          console.error(
            '[GraphQL] Falha na Subscription de pedidos:',
            error,
          )
          setStatus('error')
        },

        complete: () => {
          setStatus('idle')
        },
      },
    )

    // Encerra a assinatura quando o cliente mudar ou o Provider desmontar.
    return () => {
      dispose()
      unsubscribeStatus()
    }
  }, [clienteId])

  // Só disponibiliza eventos pertencentes ao cliente atual.
  const events =
    received.clienteId === clienteId
      ? received.events
      : []

  // Atualiza as abas de checkout conforme chegam os eventos.
  useEffect(() => {
    for (const [pedidoId, checkout] of abas.current) {
      const eventosPedido = events.filter(
        (evento) => evento.pedidoId === pedidoId,
      )

      if (checkout.atualizar(eventosPedido)) {
        abas.current.delete(pedidoId)
      }
    }
  }, [events, pedidos])

  // Persiste os pedidos criados neste navegador.
  useEffect(() => {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(pedidos))
    } catch {
      // Storage indisponível: ignora.
    }
  }, [pedidos])

  const addPedido = (pedido) => {
    setPedidos((prev) => [
      {
        ...pedido,
        criadoEm: new Date().toISOString(),
      },
      ...prev,
    ])
  }

  function iniciarCheckout() {
    const checkout = reservarCheckout()

    return {
      associar: (pedidoId) => {
        abas.current.set(pedidoId, checkout)
      },

      cancelar: () => {
        checkout.cancelar()
      },
    }
  }

  const value = useMemo(
    () => ({
      pedidos,
      addPedido,
      events,
      status,
      iniciarCheckout,
    }),
    [pedidos, events, status],
  )

  return (
    <PedidosContext.Provider value={value}>
      {children}
    </PedidosContext.Provider>
  )
}

// eslint-disable-next-line react-refresh/only-export-components
export function usePedidos() {
  const ctx = useContext(PedidosContext)

  if (!ctx) {
    throw new Error(
      'usePedidos deve ser usado dentro de <PedidosProvider>',
    )
  }

  return ctx
}
