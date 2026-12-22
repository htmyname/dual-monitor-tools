#region copyright
// This file is part of Dual Monitor Tools which is a set of tools to assist
// users with multiple monitor setups.
// Copyright (C) 2015  Gerald Evans
// 
// Dual Monitor Tools is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
// 
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
// 
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <http://www.gnu.org/licenses/>.
#endregion

namespace DMT.Modules
{
	using System;
	using System.Windows.Forms;

	class ModuleOptionNodeLeaf : ModuleOptionNode
	{
		readonly Lazy<ContainerControl> _panel;

		public ModuleOptionNodeLeaf(string name, Func<ContainerControl> createPanel, bool advanced = false)
			: base(name)
		{
			_panel = new Lazy<ContainerControl>(createPanel);
			Advanced = advanced;
		}

		public bool Advanced { get; private set; }
		public ContainerControl OptionPanel { get { return _panel.Value; } }
	}
}
