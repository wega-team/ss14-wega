using Robust.Shared.Map;
// Corvax-Wega-Medstuff-Start
using System.Collections.Generic;
using Robust.Shared.GameObjects;
// Corvax-Wega-Medstuff-End

namespace Content.Server.Chemistry.Components
{
    [RegisterComponent]
    public sealed partial class VaporComponent : Component
    {
        /// <summary>
        /// Stores data on the previously reacted tile.
        /// </summary>
        [DataField]
        public TileRef? PreviousTileRef;

        /// <summary>
        /// Percentage of the reagent that is reacted with the TileReaction.
        /// </summary>
        [DataField]
        public float TransferAmountPercentage;

        /// <summary>
        /// Minimum amount of reagent transferred.
        /// </summary>
        [DataField]
        public float MinimumTransferAmount = 0.05f;

        [DataField]
        public bool Active;
        // Corvax-Wega-Medstuff-Start
        /// <summary>
        /// Entities that have already received reagent during this spray.
        /// Shared between all vapor clouds of one spray.
        /// </summary>
        [ViewVariables]
        public HashSet<EntityUid> ReactedEntities = new();
        // Corvax-Wega-Medstuff-End
    }
}
