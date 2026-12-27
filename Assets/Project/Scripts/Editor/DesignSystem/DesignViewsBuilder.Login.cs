using System.Linq;
using Chang.Services.Auth;
using Chang.UI;
using Chang.UI.DesignSystem;
using DMZ.Legacy.LoginScreen;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Chang.Editor.DesignSystem
{
    public static partial class DesignViewsBuilder
    {
        private const string GoogleIconPath = "Assets/Project/UI/Brand/google_g.svg";

        /// <summary>
        /// Login screen for <see cref="LogInView"/> (the DMZ.Legacy.LoginScreen submodule). The design draws only the first step
        /// (sign in with a name or as a guest); the name and password form, the signed-in panel and the guest card
        /// (keep the progress with a name) are cards built from the design components (Dialog card, TextField, Segmented, buttons)
        /// over the same screen. "Continue with Google" (the login screen and the guest card) is not drawn in the design either:
        /// it is the design's Secondary button with the Google logo in its icon slot.
        /// </summary>
        private static void BuildLogin()
        {
            var screen = Screen("Login");
            var input = LoadPrefab($"{PopupRoot}/LabelAndInput.prefab");

            BuildPrefab($"{ViewsRoot}/LoginView.prefab", root =>
            {
                Stretch((RectTransform)root.transform);

                // Fills the screen outside the column (landscape, tablets) with the design background.
                var background = Child(root.transform, "Background", 0);
                Stretch(background);
                var bgImage = GetOrAdd<Image>(background);
                bgImage.color = Q<Graphic>(screen, PenpotUiBuilder.BackgroundName).color;
                bgImage.raycastTarget = true;

                var column = Child(root.transform, "Column", 1);
                GetOrAdd<WidthLimiter>(column);

                var login = Instance(screen, column, "Login");
                Stretch(login);

                // ---- select login type: the design screen ----
                var actions = Q(login, "Actions");
                var nameBtn = Q(actions, "Chang DS / Button / Secondary");
                var guestBtn = Q(actions, "Chang DS / Button / Primary");
                Localize(Q(nameBtn, "Label"), "Login.SignInWithName");
                Localize(Q(guestBtn, "Label"), "Login.ContinueAsGuest");
                Localize(Q(actions, "Your progress is saved t"), "Login.CloudHint");
                Localize(Q(actions, "สวัสดี! Let’s start"), "Login.Start");
                Localize(Q(login, "Brand|Learn Thai, one word at"), "Login.Tagline");

                // ---- external providers: under the title, the column grows up by the new button ----
                var nameBtnHeight = ((RectTransform)nameBtn).sizeDelta.y;
                var googleBtn = ProviderButton(actions, "GoogleBtn", nameBtnHeight);
                googleBtn.transform.SetSiblingIndex(1);
                var selectStatus = Hint(actions, "SelectStatusLbl");
                selectStatus.alignment = TextAlignmentOptions.Center;
                selectStatus.textWrappingMode = TextWrappingModes.Normal;
                selectStatus.color = PenpotDocument.ParseColor("#e04f4a");
                selectStatus.transform.SetSiblingIndex(actions.childCount - 2);
                var designActions = (RectTransform)Q(screen, "Actions");
                var actionsLayout = actions.GetComponent<VerticalLayoutGroup>();
                var grow = nameBtnHeight + (actionsLayout != null ? actionsLayout.spacing : 0f);
                var actionsRt = (RectTransform)actions;
                actionsRt.sizeDelta = designActions.sizeDelta + new Vector2(0f, grow);
                actionsRt.anchoredPosition = designActions.anchoredPosition + new Vector2(0f, grow * 0.5f);

                // ---- log in / sign up ----
                var logIn = Card(column, "LogInState");
                var logInContent = Q(logIn, "Content");

                var tabs = Instance(Component("Segmented/Repeat mode"), logInContent, "Tabs");
                Hide(tabs, "Mixed");
                var tabLayout = tabs.GetComponent<HorizontalLayoutGroup>();
                if (tabLayout != null)
                {
                    tabLayout.childControlWidth = true;
                    tabLayout.childForceExpandWidth = true;
                }

                var logInTab = Q(tabs, "Words");
                var signUpTab = Q(tabs, "Sentences");
                Localize(Q(logInTab, "Words"), "Login.LogIn", "Log in");
                Localize(Q(signUpTab, "Sentences"), "Login.SignUp", "Sign up");
                var logInToggle = ToggleOn(logInTab);
                var signUpToggle = ToggleOn(signUpTab);
                var tabSelection = GetOrAdd<DesignSelection>(tabs);
                Set(tabSelection, ("_items", Objects(new[] { (RectTransform)logInTab, (RectTransform)signUpTab })),
                    ("_designSelectedIndex", 0), ("_designNormalIndex", 1));
                Set(GetOrAdd<ToggleSelection>(tabs), ("_selection", tabSelection), ("_toggles", Objects(new[] { logInToggle, signUpToggle })));

                var nameField = Field(input, logInContent, "Name", "Login.Name", "Name", false);
                var nameHint = Hint(logInContent, "NameLbl");
                var passwordField = Field(input, logInContent, "Password", "Login.Password", "Password", true);
                var passwordHint = Hint(logInContent, "PasswordLbl");
                var status = Hint(logInContent, "StatusLbl");

                var authButtons = Row(logInContent, "AuthButtons");
                var back = CardButton("Button/Ghost", authButtons, "BackBtn", "Login.Back", "Back");
                var logInBtn = CardButton("Button/Primary", authButtons, "LogInBtn", "Login.LogIn", "Log in");
                var signUpBtn = CardButton("Button/Primary", authButtons, "SignUpBtn", "Login.SignUp", "Sign up");

                // ---- signed in: the design's account cards (AccountCard / Default, AccountCard / Confirm) ----
                // the earlier build made this panel from a Dialog card in code
                var oldLogged = column.Find("LoggedState");
                if (oldLogged != null)
                {
                    Object.DestroyImmediate(oldLogged.gameObject);
                }

                var logged = Child(column, "AccountState");
                Stretch(logged);
                var account = BottomCard(logged, "AccountCard/Default", "Account");
                var accountFitter = GetOrAdd<ContentSizeFitter>(account);
                accountFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                accountFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var confirm = BottomCard(logged, "AccountCard/Confirm", "Confirm");
                var confirmFitter = GetOrAdd<ContentSizeFitter>(confirm);
                confirmFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                confirmFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                Localize(Q(account, "Header|Title"), "Login.Account", "Account");
                Localize(Q(account, "Buttons|LogOut|Label"), "Lobby.Profile.LogOut", "Log out");
                Localize(Q(account, "Buttons|Delete|Label"), "Login.Delete", "Delete account");
                var logOutBtn = ButtonOn(Q(account, "Buttons|LogOut"));
                var deleteBtn = ButtonOn(Q(account, "Buttons|Delete"));
                var closeBtn = ButtonOn(Q(account, "Close"));

                var identitiesSection = Child(account, "IdentitiesSection");
                var identitiesLayout = GetOrAdd<VerticalLayoutGroup>(identitiesSection);
                identitiesLayout.spacing = 8f;
                identitiesLayout.childControlWidth = true;
                identitiesLayout.childControlHeight = true;
                identitiesLayout.childForceExpandWidth = true;
                identitiesLayout.childForceExpandHeight = false;
                var identitiesLe = GetOrAdd<LayoutElement>(identitiesSection);
                identitiesLe.flexibleWidth = 1f;
                identitiesSection.SetSiblingIndex(Q(account, "Buttons").GetSiblingIndex());

                var identitiesHeader = Hint(identitiesSection, "IdentitiesHeaderLbl");
                identitiesHeader.alignment = TextAlignmentOptions.Left;
                Localize(identitiesHeader.transform, "Login.LinkedMethods", "Sign-in methods");

                var googleRow = BuildIdentityRow(identitiesSection, "GoogleIdentityRow", GoogleSignInProvider.ProviderId, "Login.MethodGoogle", "Google");
                var passwordRow = BuildIdentityRow(identitiesSection, "PasswordIdentityRow", AccountIdentitiesPanel.PasswordProviderId, "Login.MethodPassword", "Name and password");

                var lastMethodHint = Hint(identitiesSection, "LastMethodHintLbl");
                lastMethodHint.alignment = TextAlignmentOptions.Left;
                lastMethodHint.textWrappingMode = TextWrappingModes.Normal;
                Localize(lastMethodHint.transform, "Login.LastMethodHint", "Keep at least one sign-in method.");
                Hide(lastMethodHint.transform);

                var accountStatus = Hint(identitiesSection, "AccountStatusLbl");
                accountStatus.alignment = TextAlignmentOptions.Left;
                accountStatus.textWrappingMode = TextWrappingModes.Normal;
                accountStatus.color = PenpotDocument.ParseColor("#e04f4a");
                var accountStatusLe = GetOrAdd<LayoutElement>(accountStatus.gameObject);
                accountStatusLe.minWidth = 0f;
                accountStatusLe.preferredWidth = 0f;
                accountStatusLe.flexibleWidth = 1f;
                Hide(accountStatus.transform);

                var conflict = BottomCard(logged, "AccountCard/Confirm", "ConflictCard");
                var conflictFitter = GetOrAdd<ContentSizeFitter>(conflict);
                conflictFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                conflictFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var conflictTitle = Q<TMP_Text>(conflict.gameObject, "Title");
                var conflictBody = Q<TMP_Text>(conflict.gameObject, "Body");
                Localize(conflictTitle.transform, "Login.ConflictTitle", "Account already in use");
                Localize(conflictBody.transform, "Login.ConflictBody",
                    "This sign-in method already belongs to another player. Your two accounts won’t be merged.");
                Localize(Q(conflict, "Buttons|Back|Label"), "Login.Stay", "Stay");
                Localize(Q(conflict, "Buttons|Delete|Label"), "Login.SwitchAccount", "Switch account");
                var stayBtn = ButtonOn(Q(conflict, "Buttons|Back"));
                var switchBtn = ButtonOn(Q(conflict, "Buttons|Delete"));
                Hide(conflict);

                Localize(Q(confirm, "Title"), "Login.DeleteTitle", "Delete account?");
                Localize(Q(confirm, "Body"), "Login.DeleteConfirm", "All your progress will be lost. This can’t be undone.");
                Localize(Q(confirm, "Buttons|Back|Label"), "Login.Back", "Back");
                Localize(Q(confirm, "Buttons|Delete|Label"), "Login.DeleteSure", "Delete");
                var confirmStatus = Hint(confirm, "ConfirmStatusLbl");
                confirmStatus.alignment = TextAlignmentOptions.Left;
                confirmStatus.textWrappingMode = TextWrappingModes.Normal;
                confirmStatus.color = PenpotDocument.ParseColor("#e04f4a");
                var confirmStatusLe = GetOrAdd<LayoutElement>(confirmStatus.gameObject);
                confirmStatusLe.minWidth = 0f;
                confirmStatusLe.preferredWidth = 0f;
                confirmStatusLe.flexibleWidth = 1f;
                var confirmButtons = Q(confirm, "Buttons");
                if (confirmStatus.transform.GetSiblingIndex() > confirmButtons.GetSiblingIndex())
                {
                    confirmStatus.transform.SetSiblingIndex(confirmButtons.GetSiblingIndex());
                }
                Hide(confirmStatus.transform);
                var notSureBtn = ButtonOn(Q(confirm, "Buttons|Back"));
                var sureBtn = ButtonOn(Q(confirm, "Buttons|Delete"));
                Hide(confirm);

                // ---- a guest: keep the progress with a name, a card over the account card (not drawn in the design yet) ----
                var guest = Card(logged, "GuestCard");
                guest.anchoredPosition = new Vector2(0f, 24f + DesignSize(Component("AccountCard/Default")).y + 12f);
                var guestContent = Q(guest, "Content");
                var guestHint = Hint(guestContent, "GuestHint");
                guestHint.alignment = TextAlignmentOptions.Center;
                guestHint.textWrappingMode = TextWrappingModes.Normal;
                Localize(guestHint.transform, "Login.GuestHint",
                    "You are playing as a guest. Sign in with Google or a name and password to keep your progress.");
                var guestGoogleBtn = ProviderButton(guestContent, "GoogleBtn", 56f);
                var saveProgressBtn = CardButton("Button/Primary", guestContent, "SaveProgressBtn", "Login.SaveProgress", "Save my progress");
                var guestStatus = Hint(guestContent, "GuestStatusLbl");
                guestStatus.alignment = TextAlignmentOptions.Center;
                guestStatus.textWrappingMode = TextWrappingModes.Normal;
                guestStatus.color = PenpotDocument.ParseColor("#e04f4a");
                guestGoogleBtn.transform.SetSiblingIndex(1);

                Hide(logged);

                // ---- awaiting a server response ----
                var blocker = Blocker(root.transform, "LoadingBlocker");
                blocker.color = new Color(0.114f, 0.129f, 0.251f, 0.45f);
                blocker.transform.SetAsLastSibling();
                Hide(blocker.transform);

                var view = GetOrAdd<LogInView>(root);
                Set(view,
                    ("_selectLoginTypeState", actions),
                    ("_logInState", logIn),
                    ("_loggedState", logged),
                    ("_userAndPasswordBtn", ButtonOn(nameBtn)),
                    ("_guestBtn", ButtonOn(guestBtn)),
                    ("_nameLbl", nameHint),
                    ("_loginFld", nameField),
                    ("_passwordLbl", passwordHint),
                    ("_passwordFld", passwordField),
                    ("_statusLbl", status),
                    ("_backBtn", back),
                    ("_signUpBtn", signUpBtn),
                    ("_logInBtn", logInBtn),
                    ("_switchLogInTgl", logInToggle),
                    ("_switchSignUpTgl", signUpToggle),
                    ("_logoutContent", account.gameObject),
                    ("_logOutBtn", logOutBtn),
                    ("_deleteBtn", deleteBtn),
                    ("_confirmContent", confirm.gameObject),
                    ("_confirmStatusLbl", confirmStatus),
                    ("_notSureBtn", notSureBtn),
                    ("_sureBtn", sureBtn),
                    ("_closeBtn", closeBtn),
                    ("_guestContent", guest.gameObject),
                    ("_saveProgressBtn", saveProgressBtn),
                    ("_validColor", PenpotDocument.ParseColor("#8a8fa8")),
                    ("_invalidColor", PenpotDocument.ParseColor("#e04f4a")),
                    ("_validInputTextColor", PenpotDocument.ParseColor("#1d2140")),
                    ("_invalidInputTextColor", PenpotDocument.ParseColor("#e04f4a")),
                    ("_loadingBlocker", blocker.gameObject),
                    ("_selectStatusLbl", selectStatus),
                    ("_guestStatusLbl", guestStatus));
                SetProviderButtons(view, "_providerBtns", (GoogleSignInProvider.ProviderId, googleBtn));
                SetProviderButtons(view, "_guestProviderBtns", (GoogleSignInProvider.ProviderId, guestGoogleBtn));

                var identitiesPanel = GetOrAdd<AccountIdentitiesPanel>(root);
                Set(identitiesPanel,
                    ("_accountCard", account.gameObject),
                    ("_openDeleteButton", deleteBtn),
                    ("_closeConfirmButton", notSureBtn),
                    ("_sectionRoot", identitiesSection.gameObject),
                    ("_headerLabel", identitiesHeader),
                    ("_statusLabel", accountStatus),
                    ("_lastMethodHint", lastMethodHint),
                    ("_conflictCard", conflict.gameObject),
                    ("_conflictTitleLabel", conflictTitle),
                    ("_conflictBodyLabel", conflictBody),
                    ("_stayButton", stayBtn),
                    ("_switchButton", switchBtn));
                SetIdentityRows(identitiesPanel, googleRow, passwordRow);
            });
        }

        private static AccountIdentitiesPanel.MethodRow BuildIdentityRow(
            Transform parent,
            string name,
            string providerId,
            string titleKey,
            string titleFallback)
        {
            var row = Child(parent, name);
            var rowLayout = GetOrAdd<HorizontalLayoutGroup>(row);
            rowLayout.spacing = 8f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            var textCol = Child(row, "Labels");
            var textLayout = GetOrAdd<VerticalLayoutGroup>(textCol);
            textLayout.spacing = 2f;
            textLayout.childControlWidth = true;
            textLayout.childControlHeight = true;
            textLayout.childForceExpandWidth = true;
            textLayout.childForceExpandHeight = false;
            GetOrAdd<LayoutElement>(textCol).flexibleWidth = 1f;

            var title = Hint(textCol, "TitleLbl");
            title.alignment = TextAlignmentOptions.Left;
            Localize(title.transform, titleKey, titleFallback);

            var detail = Hint(textCol, "DetailLbl");
            detail.alignment = TextAlignmentOptions.Left;
            Hide(detail.transform);

            var linkBtn = CardButton("Button/Secondary", row, "LinkBtn", "Login.Link", "Link");
            var linkLe = GetOrAdd<LayoutElement>(linkBtn.gameObject);
            linkLe.minWidth = 96f;
            linkLe.preferredWidth = 96f;
            linkLe.minHeight = linkLe.preferredHeight = 44f;
            linkLe.flexibleWidth = 0f;

            var unlinkBtn = CardButton("Button/Ghost", row, "UnlinkBtn", "Login.Unlink", "Unlink");
            var unlinkLe = GetOrAdd<LayoutElement>(unlinkBtn.gameObject);
            unlinkLe.minWidth = 96f;
            unlinkLe.preferredWidth = 96f;
            unlinkLe.minHeight = unlinkLe.preferredHeight = 44f;
            unlinkLe.flexibleWidth = 0f;
            Hide(unlinkBtn.transform);

            return new AccountIdentitiesPanel.MethodRow
            {
                ProviderId = providerId,
                RowObject = row.gameObject,
                TitleLabel = title,
                DetailLabel = detail,
                LinkButton = linkBtn,
                UnlinkButton = unlinkBtn,
            };
        }

        private static void SetIdentityRows(AccountIdentitiesPanel panel, params AccountIdentitiesPanel.MethodRow[] rows)
        {
            var so = new SerializedObject(panel);
            var list = so.FindProperty("_rows");
            list.arraySize = rows.Length;
            for (var i = 0; i < rows.Length; i++)
            {
                var element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative(nameof(AccountIdentitiesPanel.MethodRow.ProviderId)).stringValue = rows[i].ProviderId;
                element.FindPropertyRelative(nameof(AccountIdentitiesPanel.MethodRow.RowObject)).objectReferenceValue = rows[i].RowObject;
                element.FindPropertyRelative(nameof(AccountIdentitiesPanel.MethodRow.TitleLabel)).objectReferenceValue = rows[i].TitleLabel;
                element.FindPropertyRelative(nameof(AccountIdentitiesPanel.MethodRow.DetailLabel)).objectReferenceValue = rows[i].DetailLabel;
                element.FindPropertyRelative(nameof(AccountIdentitiesPanel.MethodRow.LinkButton)).objectReferenceValue = rows[i].LinkButton;
                element.FindPropertyRelative(nameof(AccountIdentitiesPanel.MethodRow.UnlinkButton)).objectReferenceValue = rows[i].UnlinkButton;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>"Continue with Google": the design's Secondary button with the Google logo in its icon slot.</summary>
        private static Button ProviderButton(Transform parent, string name, float height)
        {
            var button = Instance(Component("Button/Secondary"), parent, name);
            var le = GetOrAdd<LayoutElement>(button);
            le.minHeight = le.preferredHeight = height;
            le.flexibleWidth = 1f;
            Localize(Q(button, "Label"), "Login.ContinueWithGoogle", "Continue with Google");

            var slot = button.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("icon /"));
            if (slot != null)
            {
                Show(slot);
                foreach (Transform child in slot)
                {
                    if (child.name != "BrandIcon")
                    {
                        Hide(child);
                    }
                }

                var icon = Child(slot, "BrandIcon");
                Stretch(icon);
                var image = GetOrAdd<Image>(icon);
                image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GoogleIconPath);
                image.color = Color.white;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
            else
            {
                Debug.LogWarning($"{nameof(DesignViewsBuilder)}: Button/Secondary has no icon slot, {name} is built without the Google logo");
            }

            return ButtonOn(button);
        }

        private static void SetProviderButtons(LogInView view, string field, params (string providerId, Button button)[] buttons)
        {
            var so = new SerializedObject(view);
            var list = so.FindProperty(field);
            list.arraySize = buttons.Length;
            for (var i = 0; i < buttons.Length; i++)
            {
                var element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative(nameof(LogInView.ProviderButton.ProviderId)).stringValue = buttons[i].providerId;
                element.FindPropertyRelative(nameof(LogInView.ProviderButton.Button)).objectReferenceValue = buttons[i].button;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A design card component at the bottom of the screen, as tall as the design draws it.</summary>
        private static RectTransform BottomCard(Transform parent, string component, string name)
        {
            var card = Instance(Component(component), parent, name);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0f);
            card.pivot = new Vector2(0.5f, 0f);
            card.sizeDelta = DesignSize(Component(component));
            card.anchoredPosition = new Vector2(0f, 24f);
            return card;
        }

        /// <summary>The design's dialog card at the bottom of the screen, its sample content hidden; returns the card with a "Content" column.</summary>
        private static RectTransform Card(Transform parent, string name)
        {
            var card = Instance(Component("Dialog/Confirm"), parent, name);
            card.anchorMin = new Vector2(0.5f, 0f);
            card.anchorMax = new Vector2(0.5f, 0f);
            card.pivot = new Vector2(0.5f, 0f);
            card.anchoredPosition = new Vector2(0f, 24f);
            var fitter = GetOrAdd<ContentSizeFitter>(card);
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var dialogParts = Component("Dialog/Confirm").transform.Cast<Transform>()
                .Select(t => t.name)
                .Where(n => !n.StartsWith("#"))
                .ToList();
            foreach (Transform t in card)
            {
                if (dialogParts.Contains(t.name))
                {
                    Hide(t);
                }
            }

            var content = Child(card, "Content");
            var layout = GetOrAdd<VerticalLayoutGroup>(content);
            layout.spacing = 12f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            GetOrAdd<LayoutElement>(content).flexibleWidth = 1f;
            Hide(card);
            return card;
        }

        private static TMP_InputField Field(GameObject input, Transform parent, string name, string labelKey, string label, bool password)
        {
            var field = Instance(input, parent, name);
            Localize(Q(field, "Label"), labelKey, label);
            // The placeholder repeats the label.
            Q<TMP_Text>(field.gameObject, "Field|Placeholder").text = string.Empty;
            var inputField = Q<TMP_InputField>(field.gameObject, "Field");
            inputField.contentType = password ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
            inputField.lineType = TMP_InputField.LineType.SingleLine;
            return inputField;
        }

        /// <summary>A small text under a field: validation hints, the server answer.</summary>
        private static TMP_Text Hint(Transform parent, string name)
        {
            var rt = Child(parent, name);
            var text = CopyText(rt.gameObject, Q<TMP_Text>(Component("TextField/TextField"), "Label"));
            text.text = string.Empty;
            text.alignment = TextAlignmentOptions.Left;
            return text;
        }

        private static RectTransform Row(Transform parent, string name)
        {
            var row = Child(parent, name);
            var layout = GetOrAdd<HorizontalLayoutGroup>(row);
            layout.spacing = 12f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return row;
        }

        private static Button CardButton(string component, Transform parent, string name, string key, string label)
        {
            var button = Instance(Component(component), parent, name);
            var le = GetOrAdd<LayoutElement>(button);
            le.minHeight = le.preferredHeight = 56f;
            le.flexibleWidth = 1f;
            Localize(Q(button, "Label"), key, label);
            return ButtonOn(button);
        }
    }
}
