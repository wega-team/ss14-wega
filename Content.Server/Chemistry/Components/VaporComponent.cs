using Robust.Shared.Map;
using System.Collections.Generic; // Corvax-Wega-Medstuff
using Robust.Shared.GameObjects; // Corvax-Wega-Medstuff

namespace Content.Server.Chemistry.Components
{
    [RegisterComponent]
    public sealed partial class VaporComponent : Component
    {
        /// <summary>
        /// Stores data on the previously reacted tile. We only want to do reaction checks once per tile.
        /// </summary>
        [DataField]
        public TileRef? PreviousTileRef;

        /// <summary>
        /// Percentage of the reagent that is reacted with the TileReaction.
        /// </summary>
        /// <example>
        /// 0.5 = 50% of the reagent is reacted.
        /// </example>
        [DataField]
        public float TransferAmountPercentage;

        /// <summary>
        /// The minimum amount of the reagent that will be reacted with the TileReaction.
        /// We do this to prevent floating point issues. A reagent with a low percentage transfer amount will
        /// transfer 0.01~ forever and never get deleted.
        /// <remarks>Defaults to 0.05 if not defined, a good general value.</remarks>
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
