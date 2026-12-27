using System;
using System.Collections.Generic;
using Chang.Services;
using Chang.Services.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.UI
{
    public class AccountIdentitiesPanel : MonoBehaviour
    {
        public const string PasswordProviderId = "password";

        [Serializable]
        public class MethodRow
        {
            public string ProviderId;
            public GameObject RowObject;
            public TMP_Text TitleLabel;
            public TMP_Text DetailLabel;
            public Button LinkButton;
            public Button UnlinkButton;
        }

        [Header("Linked Methods Section")]
        [SerializeField] private GameObject _accountCard;
        [SerializeField] private Button _openDeleteButton;
        [SerializeField] private Button _closeConfirmButton;
        [SerializeField] private GameObject _sectionRoot;
        [SerializeField] private TMP_Text _headerLabel;
        [SerializeField] private TMP_Text _statusLabel;
        [SerializeField] private TMP_Text _lastMethodHint;
        [SerializeField] private List<MethodRow> _rows = new();

        [Header("Conflict Prompt")]
        [SerializeField] private GameObject _conflictCard;
        [SerializeField] private TMP_Text _conflictTitleLabel;
        [SerializeField] private TMP_Text _conflictBodyLabel;
        [SerializeField] private Button _stayButton;
        [SerializeField] private Button _switchButton;

        public Action<string> OnLinkRequested;
        public Action<string> OnUnlinkRequested;
        public Action OnConflictStayClicked;
        public Action OnConflictSwitchClicked;

        private readonly Dictionary<string, string> _linkedIdentityIds = new();
        private bool _listenersBound;

        public GameObject AccountCard => _accountCard;
        public GameObject SectionRoot => _sectionRoot;
        public TMP_Text StatusLabel => _statusLabel;
        public GameObject ConflictCard => _conflictCard;
        public IReadOnlyList<MethodRow> Rows => _rows;
        public Button StayButton => _stayButton;
        public Button SwitchButton => _switchButton;

        private void Awake()
        {
            BindListeners();
            ClearStatus();
            HideConflict();
        }

        private void OnDestroy()
        {
            foreach (var row in _rows)
            {
                if (row == null)
                {
                    continue;
                }

                if (row.LinkButton != null)
                {
                    row.LinkButton.onClick.RemoveAllListeners();
                }

                if (row.UnlinkButton != null)
                {
                    row.UnlinkButton.onClick.RemoveAllListeners();
                }
            }

            if (_stayButton != null)
            {
                _stayButton.onClick.RemoveAllListeners();
            }

            if (_switchButton != null)
            {
                _switchButton.onClick.RemoveAllListeners();
            }

            if (_openDeleteButton != null)
            {
                _openDeleteButton.onClick.RemoveListener(ClearStatus);
            }

            if (_closeConfirmButton != null)
            {
                _closeConfirmButton.onClick.RemoveListener(ClearStatus);
            }
        }

        public void BindListeners()
        {
            if (_listenersBound)
            {
                return;
            }

            _listenersBound = true;
            foreach (var row in _rows)
            {
                if (row == null)
                {
                    continue;
                }

                string providerId = row.ProviderId;
                if (row.LinkButton != null)
                {
                    row.LinkButton.onClick.AddListener(() =>
                    {
                        ClearStatus();
                        OnLinkRequested?.Invoke(providerId);
                    });
                }

                if (row.UnlinkButton != null)
                {
                    row.UnlinkButton.onClick.AddListener(() =>
                    {
                        ClearStatus();
                        if (_linkedIdentityIds.TryGetValue(providerId, out string identityId))
                        {
                            OnUnlinkRequested?.Invoke(identityId);
                        }
                    });
                }
            }

            if (_stayButton != null)
            {
                _stayButton.onClick.AddListener(() => OnConflictStayClicked?.Invoke());
            }

            if (_switchButton != null)
            {
                _switchButton.onClick.AddListener(() => OnConflictSwitchClicked?.Invoke());
            }

            if (_openDeleteButton != null)
            {
                _openDeleteButton.onClick.AddListener(ClearStatus);
            }

            if (_closeConfirmButton != null)
            {
                _closeConfirmButton.onClick.AddListener(ClearStatus);
            }
        }

        public void SetVisible(bool visible)
        {
            if (_sectionRoot != null)
            {
                _sectionRoot.SetActive(visible);
            }

            if (!visible)
            {
                ClearStatus();
            }
        }

        public void Render(IReadOnlyCollection<BackendIdentity> identities, IReadOnlyCollection<string> supportedProviders)
        {
            BindListeners();
            _linkedIdentityIds.Clear();

            var byProvider = new Dictionary<string, BackendIdentity>(StringComparer.OrdinalIgnoreCase);
            int nonGuestCount = 0;

            if (identities != null)
            {
                foreach (var identity in identities)
                {
                    if (identity == null || string.IsNullOrEmpty(identity.Provider))
                    {
                        continue;
                    }

                    if (!string.Equals(identity.Provider, "guest", StringComparison.OrdinalIgnoreCase))
                    {
                        nonGuestCount++;
                        byProvider[identity.Provider] = identity;
                        _linkedIdentityIds[identity.Provider] = identity.IdentityId;
                    }
                }
            }

            var supportedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { PasswordProviderId };
            if (supportedProviders != null)
            {
                foreach (string id in supportedProviders)
                {
                    if (!string.IsNullOrEmpty(id))
                    {
                        supportedSet.Add(id);
                    }
                }
            }

            if (_headerLabel != null)
            {
                _headerLabel.text = LocalizationService.Localize("Login.LinkedMethods", "Sign-in methods");
            }

            foreach (var row in _rows)
            {
                if (row?.RowObject == null)
                {
                    continue;
                }

                bool isLinked = byProvider.TryGetValue(row.ProviderId, out BackendIdentity linked);
                bool isSupported = supportedSet.Contains(row.ProviderId);
                row.RowObject.SetActive(isLinked || isSupported);

                if (row.DetailLabel != null)
                {
                    bool hasDetail = isLinked && !string.IsNullOrEmpty(linked.DisplayLabel);
                    row.DetailLabel.text = hasDetail ? linked.DisplayLabel : string.Empty;
                    row.DetailLabel.gameObject.SetActive(hasDetail);
                }

                if (row.LinkButton != null)
                {
                    row.LinkButton.gameObject.SetActive(!isLinked);
                }

                if (row.UnlinkButton != null)
                {
                    row.UnlinkButton.gameObject.SetActive(isLinked);
                    row.UnlinkButton.interactable = isLinked && nonGuestCount > 1;
                }
            }

            if (_lastMethodHint != null)
            {
                bool showHint = nonGuestCount <= 1;
                _lastMethodHint.text = showHint
                    ? LocalizationService.Localize("Login.LastMethodHint", "Keep at least one sign-in method.")
                    : string.Empty;
                _lastMethodHint.gameObject.SetActive(showHint);
            }
        }

        public void ShowStatus(string message)
        {
            if (_statusLabel == null)
            {
                return;
            }

            bool hasText = !string.IsNullOrEmpty(message);
            _statusLabel.text = hasText ? message : string.Empty;
            _statusLabel.gameObject.SetActive(hasText);
        }

        public void ClearStatus()
        {
            ShowStatus(string.Empty);
        }

        public void ShowConflict(string title = null, string body = null)
        {
            ClearStatus();
            if (_conflictTitleLabel != null)
            {
                _conflictTitleLabel.text = title ?? LocalizationService.Localize("Login.ConflictTitle", "Account already in use");
            }

            if (_conflictBodyLabel != null)
            {
                _conflictBodyLabel.text = body ?? LocalizationService.Localize("Login.ConflictBody",
                    "This sign-in method already belongs to another player. Your two accounts won’t be merged.");
            }

            if (_accountCard != null)
            {
                _accountCard.SetActive(false);
            }

            if (_conflictCard != null)
            {
                _conflictCard.SetActive(true);
            }
        }

        public void HideConflict()
        {
            bool wasVisible = _conflictCard != null && _conflictCard.activeSelf;
            if (_conflictCard != null)
            {
                _conflictCard.SetActive(false);
            }

            if (wasVisible && _accountCard != null)
            {
                _accountCard.SetActive(true);
            }
        }
    }
}
