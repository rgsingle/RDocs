using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Projects
{
    /// <summary>A user-authored label, URL, and optional child-page list for one menu entry.</summary>
    public sealed class SidebarNavigationItem
    {
        /// <summary>Gets the visible menu label.</summary>
        public string Label { get; }

        /// <summary>Gets the user-authored link URL.</summary>
        public string Url { get; }

        /// <summary>Gets child menu entries. Child entries are limited to one nested level.</summary>
        public IReadOnlyList<SidebarNavigationItem> Children { get; }

        /// <summary>Creates a validated menu navigation item.</summary>
        /// <param name="label">Visible menu label.</param>
        /// <param name="url">User-authored page URL.</param>
        /// <param name="children">Optional child page entries.</param>
        internal SidebarNavigationItem(string label, string url, IList<SidebarNavigationItem>? children = null)
        {
            Label = label;
            Url = url;
            Children = new ReadOnlyCollection<SidebarNavigationItem>(
                children is null ? new List<SidebarNavigationItem>() : new List<SidebarNavigationItem>(children));
        }
    }
}
