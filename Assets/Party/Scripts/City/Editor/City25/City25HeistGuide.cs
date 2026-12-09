using Alarma.Economy;
using Alarma.Player.Items;

namespace Alarma.City.Editor
{
    // Textos de partida del cuaderno de atracos (Data/Economy/GuiaDeAtracos.asset): una etapa por tipo de local, de la
    // más fácil a la más difícil, y qué productos de la tienda le corresponden. Después se editan en el asset.
    internal static class City25HeistGuide
    {
        internal static HeistStage[] Stages => new[]
        {
            new HeistStage
            {
                Title = "Minimarket", Stars = 1, Tier = ItemTier.Starter,
                HowTo = "Tu primer golpe. Compra la bolsa y la pistola en el tablero. Entra, apunta al cajero con [Clic der.]: "
                        + "levanta las manos y no aprieta la alarma. Frente a la caja, [E] saca la bolsa y mantener [E] la vacía. "
                        + "Amarra con bridas a quien quiera llamar. Sal por donde nadie mire.",
                Police = "una patrulla y dos agentes. Rompe la vista doblando esquinas y vuelve a la guarida sin estrellas para cobrar.",
                Items = new[] { "bolsa_botin", "pistola", "bridas" },
            },
            new HeistStage
            {
                Title = "Supermercado", Stars = 2, Tier = ItemTier.Starter,
                HowTo = "Más cajas y más clientes que pueden grabarte o llamar. Si una cajera te mira, la caja no se abre: "
                        + "intimídala apuntando, o fuerza la caja con la ganzúa (sin ruido) o la palanca (con ruido, pero la deja "
                        + "abierta). Vacía varias cajas rápido: cuanto más tardas, más testigos.",
                Police = "dos patrullas. Te siguen si te ven, pero no te embisten todavía.",
                Items = new[] { "ganzua", "palanca" },
            },
            new HeistStage
            {
                Title = "Joyería", Stars = 3, Tier = ItemTier.Mid,
                HowTo = "Vitrinas y un guardia con porra. El cortavidrios o la ganzúa abren una vitrina sin ruido; la palanca "
                        + "o un disparo rompen el vidrio y salta la alarma. Al guardia lo derriban el táser o tres golpes seguidos con las manos vacías [Clic izq.], o apúntale de cerca. La caja "
                        + "fuerte se abre con el taladro o con el código de una nota. El humo tapa la vista de todos para escapar.",
                Police = "llegan rápido, dan menos tiempo tras el «¡Alto!» y, si huyes en auto, te embisten para hacerte girar.",
                Items = new[] { "cortavidrios", "taser", "taladro", "hackeo", "humo", "escopeta" },
            },
            new HeistStage
            {
                Title = "Banco", Stars = 4, Tier = ItemTier.Advanced,
                HowTo = "El golpe grande. El EMP apaga cámaras y alarma un rato; la granada aturdidora tumba a los guardias "
                        + "de una vez. La bóveda se abre con termita. Planea la salida antes de entrar: el gancho sube a los "
                        + "techos y un auto esperando ayuda a escapar.",
                Police = "muchas patrullas que te cortan el paso y chocan fuerte contra tu auto. Ni pienses en pelear: huye.",
                Items = new[] { "emp", "aturdidora", "termita", "gancho", "rifle" },
            },
        };

        internal const string Footer =
            "Cada atraco exitoso sube la notoriedad de la banda: el siguiente da más estrellas y trae más policía, pero el "
            + "reducidor paga más.\n\nSolo cobras al entrar a la guarida con la bolsa y sin estrellas. Si te arrestan, "
            + "pierdes el botín y la banda paga la fianza.\n\nEn el minimapa, cada policía tiene un cono: si entras en él te "
            + "ve (se pone rojo). Escapa por fuera de los conos y del círculo de búsqueda.";
    }
}
