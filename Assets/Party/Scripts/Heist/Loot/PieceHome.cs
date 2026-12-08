using UnityEngine;

namespace Alarma.Heist.Loot
{
    // Recuerda dónde estaba cada pieza de botín (billetes, joyas) para devolverla a su lugar aunque la mano del
    // jugador la haya tomado: al soltar E antes de tiempo o al reponerse el local.
    internal sealed class PieceHome
    {
        private readonly Transform[] pieces, parents;
        private readonly Vector3[] positions;
        private readonly Quaternion[] rotations;

        public PieceHome(Transform[] items)
        {
            pieces = items ?? System.Array.Empty<Transform>();
            parents = new Transform[pieces.Length];
            positions = new Vector3[pieces.Length];
            rotations = new Quaternion[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i] == null) continue;
                parents[i] = pieces[i].parent;
                positions[i] = pieces[i].localPosition;
                rotations[i] = pieces[i].localRotation;
            }
        }

        public int Count => pieces.Length;
        public Transform this[int index] => index >= 0 && index < pieces.Length ? pieces[index] : null;

        public void ReturnAll()
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i] == null) continue;
                pieces[i].SetParent(parents[i], false);
                pieces[i].localPosition = positions[i];
                pieces[i].localRotation = rotations[i];
                pieces[i].gameObject.SetActive(true);
            }
        }

        public void HideAll() { foreach (var piece in pieces) if (piece != null) piece.gameObject.SetActive(false); }
    }
}
