// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;

namespace System.CommandLine
{
    internal sealed class ConstraintCollection : Collection<Constraint>
    {
        private readonly Symbol _owner;

        internal ConstraintCollection(Symbol owner) => _owner = owner;

        protected override void InsertItem(int index, Constraint item)
        {
            if (item is null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            item.Attach(_owner);
            base.InsertItem(index, item);
        }

        protected override void SetItem(int index, Constraint item)
        {
            if (item is null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (!ReferenceEquals(this[index], item))
            {
                item.Attach(_owner);
                this[index].Detach();
            }

            base.SetItem(index, item);
        }

        protected override void RemoveItem(int index)
        {
            this[index].Detach();
            base.RemoveItem(index);
        }

        protected override void ClearItems()
        {
            for (var i = 0; i < Count; i++)
            {
                this[i].Detach();
            }

            base.ClearItems();
        }
    }
}
