namespace Alarma.AI.Reactions
{
    // Texto de la tarjeta de información para empleados y clientes, según cómo están reaccionando. Un solo lugar para
    // el cuerpo completo (NpcReactions) y el disparador liviano de los peatones (NpcReactionTrigger).
    public static class CivilianText
    {
        public static string For(ReactionState? state, bool staff)
        {
            switch (state)
            {
                case ReactionState.Surrendered:
                case ReactionState.OfferingWrists:
                    return "Rendido. <b>Bridas:</b> amárralo para que no dé la alarma cuando dejes de apuntarle.";
                case ReactionState.Tied: return "Amarrado: ya no puede llamar a la policía.";
                case ReactionState.Recording:
                case ReactionState.SneakRecording:
                    return "¡Te está grabando con el celular! Si termina, llama a la policía: apúntale o aléjate.";
                case ReactionState.Fleeing: return "Huye asustado; puede llamar a la policía al salir.";
                case ReactionState.Staggered: return "Retrocede por el golpe: otro más puede tumbarlo.";
                case ReactionState.Fighting: return "Se defiende a puños: en guardia [Clic der.] paras sus golpes. Si sacas un arma, huye.";
                case ReactionState.Stunned:
                case ReactionState.GettingUp:
                    return "Aturdido unos segundos.";
                case ReactionState.Dead: return "Fuera de combate.";
            }
            string role = staff ? "Puede apretar el botón de alarma si te ve robando.\n" : "Si te ve armado puede huir o grabarte y llamar a la policía.\n";
            return role + "<b>Apúntale:</b> se rinde. <b>Bridas:</b> lo amarras. <b>Aturdidora:</b> lo derriba. <b>Puños</b> (manos vacías, [Clic izq.]): retrocede y huye o se defiende; varios lo tumban.";
        }
    }
}
