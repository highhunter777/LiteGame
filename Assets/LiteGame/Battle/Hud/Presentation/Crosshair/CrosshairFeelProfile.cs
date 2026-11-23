using System;
using System.Collections.Generic;

namespace LiteGame.Battle.Hud.Presentation.Crosshair
{
    public sealed class CrosshairFeelProfile
    {
        private readonly Func<Dictionary<int, CrosshairFeel>> _readRows;
        private Dictionary<int, CrosshairFeel> _rows;

        public CrosshairFeelProfile(Func<Dictionary<int, CrosshairFeel>> readRows)
        {
            _readRows = readRows ?? throw new ArgumentNullException(nameof(readRows));
        }

        public CrosshairFeelProfile(Dictionary<int, CrosshairFeel> rows)
        {
            _rows = rows ?? throw new ArgumentNullException(nameof(rows));
        }

        public bool TryGet(int weaponDefId, out CrosshairFeel feel)
            => (_rows ??= _readRows()).TryGetValue(weaponDefId, out feel);
    }
}
