using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Peek.LoreMind.Cloud;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// Reusable Entity Mind selector composite element.
    /// Used by LoreMindNPCEditor, EntityMindEditor, and ControlPanel.
    /// Wraps: Refresh button + last-synced label + error display + dropdown + ID label.
    /// </summary>
    public class EntityMindDropdown : VisualElement
    {
        public event Action<string> OnEntityMindSelected;
        public event Action OnRefreshRequested;

        private readonly Button _refreshButton;
        private readonly Label _syncLabel;
        private readonly HelpBox _errorBox;
        private readonly DropdownField _dropdown;
        private readonly Label _characterLabel;
        private readonly Label _idLabel;

        private SerializedProperty _entityMindIdProperty;
        private SerializedObject _serializedObject;
        private List<EntityMindInfo> _minds = new List<EntityMindInfo>();

        private EntityMindCache Cache => EntityMindCache.Instance;

        public EntityMindDropdown()
        {
            AddToClassList("lm-p-sm");

            // Top row: refresh + sync label
            var topRow = new VisualElement();
            topRow.AddToClassList("lm-row");
            topRow.AddToClassList("lm-mb-md");

            _refreshButton = new Button(OnRefreshClicked) { text = "Refresh" };
            _refreshButton.AddToClassList("lm-btn");
            _refreshButton.AddToClassList("lm-w-80");
            topRow.Add(_refreshButton);

            _syncLabel = new Label();
            _syncLabel.AddToClassList("lm-text-mini");
            _syncLabel.AddToClassList("lm-ml-md");
            topRow.Add(_syncLabel);

            Add(topRow);

            // Error display
            _errorBox = new HelpBox("", HelpBoxMessageType.Error);
            _errorBox.AddToClassList("lm-hidden");
            Add(_errorBox);

            // Dropdown
            _dropdown = new DropdownField("Select", new List<string> { "(Select Entity Mind)" }, 0);
            _dropdown.RegisterValueChangedCallback(OnDropdownChanged);
            Add(_dropdown);

            // Character label
            _characterLabel = new Label();
            _characterLabel.AddToClassList("lm-text-mini");
            Add(_characterLabel);

            // ID label
            _idLabel = new Label();
            _idLabel.AddToClassList("lm-text-mini");
            Add(_idLabel);
        }

        /// <summary>
        /// Bind to a serialized property for the entity mind ID.
        /// </summary>
        public void BindToProperty(SerializedObject serializedObject, string propertyPath)
        {
            _serializedObject = serializedObject;
            _entityMindIdProperty = serializedObject.FindProperty(propertyPath);
            RefreshFromCache();
        }

        /// <summary>
        /// Refresh dropdown options from the EntityMindCache.
        /// </summary>
        public void RefreshFromCache()
        {
            _minds = Cache.HasData ? Cache.GetAll() : new List<EntityMindInfo>();

            var choices = new List<string> { "(Select Entity Mind)" };
            choices.AddRange(_minds.Select(m => m.entityName));
            _dropdown.choices = choices;

            // Restore selection
            if (_entityMindIdProperty != null)
            {
                string currentId = _entityMindIdProperty.stringValue;
                int index = _minds.FindIndex(m => m.id == currentId);
                _dropdown.index = index >= 0 ? index + 1 : 0;
                UpdateLabels(index >= 0 ? _minds[index] : null, currentId);
            }

            // Update sync label
            if (Cache.HasData)
            {
                _syncLabel.text = $"Last synced: {Cache.GetLastSyncedDisplay()}";
            }
            else
            {
                _syncLabel.text = "";
            }
        }

        /// <summary>
        /// Set the loading state of the refresh button.
        /// </summary>
        public void SetLoading(bool loading)
        {
            _refreshButton.SetEnabled(!loading);
            _refreshButton.text = loading ? "Loading..." : "Refresh";
        }

        /// <summary>
        /// Display an error message.
        /// </summary>
        public void SetError(string error)
        {
            if (string.IsNullOrEmpty(error))
            {
                _errorBox.AddToClassList("lm-hidden");
            }
            else
            {
                _errorBox.RemoveFromClassList("lm-hidden");
                _errorBox.text = error;
            }
        }

        private void OnRefreshClicked()
        {
            OnRefreshRequested?.Invoke();
        }

        private void OnDropdownChanged(ChangeEvent<string> evt)
        {
            if (_entityMindIdProperty == null || _serializedObject == null)
                return;

            _serializedObject.Update();

            int selectedIndex = _dropdown.index;
            if (selectedIndex <= 0)
            {
                _entityMindIdProperty.stringValue = "";
                UpdateLabels(null, "");
            }
            else
            {
                var selectedMind = _minds[selectedIndex - 1];
                _entityMindIdProperty.stringValue = selectedMind.id;
                UpdateLabels(selectedMind, selectedMind.id);
            }

            _serializedObject.ApplyModifiedProperties();
            OnEntityMindSelected?.Invoke(_entityMindIdProperty.stringValue);
        }

        private void UpdateLabels(EntityMindInfo mind, string id)
        {
            if (mind != null)
            {
                _characterLabel.text = $"Character: {mind.entityName}";
                _characterLabel.style.display = DisplayStyle.Flex;
                _idLabel.text = $"ID: {LoreMindEditorBase.TruncateForDisplay(id, 30)}";
                _idLabel.style.display = DisplayStyle.Flex;
            }
            else
            {
                _characterLabel.style.display = DisplayStyle.None;
                _idLabel.style.display = DisplayStyle.None;
            }
        }
    }
}
