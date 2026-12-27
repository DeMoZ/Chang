using System;
using System.Collections.Generic;
using Assets.SimpleLocalization.Scripts;
using Chang;
using Chang.Services;
using DMZ.Events;
using UnityEngine;
using Debug = DMZ.DebugSystem.DMZLogger;

namespace Popup
{
    public partial class PopupManager : MonoBehaviour
    {
        private const int LanguageSelectorColumns = 3;

        [SerializeField] private PopupView popupPrefab;

        private Stack<IViewController> _popupStack = new();

        public PopupController<ChangeNamePopupModel> ShowChangeNamePopup(ChangeNamePopupModel model)
        {
            PopupView popupView = Instantiate(popupPrefab, transform);
            PopupController<ChangeNamePopupModel> popupController = new(popupView, model);

            popupController.CreatePopup(
                new PopupHeader("Change Name"),
                new PopupLabelAndInput(model.LabelText, model.NameInput.Value,
                    text => { model.NameInput.Value = text; },
                    color => { }
                ),
                new PopupButton("Cancel", () =>
                {
                    Debug.Log($"{model.GetType()} Cancelled");
                    model.OnChangeNameCancel?.Invoke();
                }, new DMZState<bool>()),
                new PopupButton("Submit",
                    () =>
                    {
                        Debug.Log($"{model.GetType()} Submitted");
                        model.OnChangeNameSubmit?.Invoke();
                    },
                    model.OnSetSubmitInteractable));

            _popupStack.Push(popupController);
            return popupController;
        }

        public PopupController<ChangeGenderPopupModel> ShowChangeGenderPopup(ChangeGenderPopupModel model)
        {
            PopupView popupView = Instantiate(popupPrefab, transform);
            PopupController<ChangeGenderPopupModel> popupController = new(popupView, model);

            popupController.CreatePopup(
                new PopupHeader("Change Gender"),
                PopupSelector.ForEnum(model.Gender),
                new PopupButton("Cancel", () =>
                {
                    Debug.Log($"{model.GetType()} Cancelled");
                    model.OnChangeGenderCancel?.Invoke();
                }, new DMZState<bool>()),
                new PopupButton("Submit", () =>
                {
                    Debug.Log($"{model.GetType()} Submitted");
                    model.OnChangeGenderSubmit?.Invoke();
                }, new DMZState<bool>()));

            _popupStack.Push(popupController);
            return popupController;
        }

        public PopupController<ChangeLanguagePopupModel> ShowChangeLanguagePopup(ChangeLanguagePopupModel model)
        {
            PopupView popupView = Instantiate(popupPrefab, transform);
            PopupController<ChangeLanguagePopupModel> popupController = new(popupView, model);

            popupController.CreatePopup(
                new PopupHeader(LocalizationManager.Localize("Lobby.Popup.ChangeLanguage.Title")),
                new PopupSelector(model.OptionNames,
                    Array.IndexOf(model.Options, model.Language.Value),
                    index => model.Language.Value = model.Options[index],
                    LanguageSelectorColumns),
                new PopupButton(LocalizationManager.Localize("Lobby.Popup.Cancel"), () =>
                {
                    Debug.Log($"{model.GetType()} Cancelled");
                    model.OnChangeLanguageCancel?.Invoke();
                }, new DMZState<bool>()),
                new PopupButton(LocalizationManager.Localize("Lobby.Popup.Submit"), () =>
                {
                    Debug.Log($"{model.GetType()} Submitted");
                    model.OnChangeLanguageSubmit?.Invoke();
                }, new DMZState<bool>()));

            _popupStack.Push(popupController);
            return popupController;
        }

        public PopupController<ErrorPopupModel> ShowErrorPopup(ErrorPopupModel model)
        {
            PopupView popupView = Instantiate(popupPrefab, transform);
            PopupController<ErrorPopupModel> popupController = new(popupView, model);

            popupController.CreatePopup(
                new PopupHeader("Error"),
                new PopupLabel(model.LabelText),
                new PopupButton("Ok", () =>
                    {
                        Debug.Log($"{model.GetType()} Ok clicked");
                        model.OnOkClicked?.Invoke();
                    }
                    , new DMZState<bool>())
            );

            _popupStack.Push(popupController);
            return popupController;
        }

        public PopupController<RetryPopupModel> ShowRetryPopup(RetryPopupModel model)
        {
            PopupView popupView = Instantiate(popupPrefab, transform);
            PopupController<RetryPopupModel> popupController = new(popupView, model);

            popupController.CreatePopup(
                new PopupHeader("Error"),
                new PopupLabel(model.LabelText),
                new PopupButton("Retry", () =>
                    {
                        Debug.Log($"{model.GetType()} Retry clicked");
                        model.OnRetryClicked?.Invoke();
                    }
                    , new DMZState<bool>())
            );

            _popupStack.Push(popupController);
            return popupController;
        }

        public PopupController<UpdatePopupModel> ShowUpdatePopup(UpdatePopupModel model)
        {
            PopupView popupView = Instantiate(popupPrefab, transform);
            PopupController<UpdatePopupModel> popupController = new(popupView, model);

            var elements = new List<IPopupElement>
            {
                new PopupHeader(LocalizationService.Localize("Lobby.Popup.Update.Title", "Update available")),
                new PopupLabel(model.LabelText),
            };

            if (model.HasStoreUrl)
            {
                elements.Add(new PopupButton(
                    LocalizationService.Localize("Lobby.Popup.Update.Button", "Update"),
                    () =>
                    {
                        Debug.Log($"{model.GetType()} Update clicked");
                        model.OnUpdateClicked?.Invoke();
                    },
                    new DMZState<bool>()));
            }

            popupController.CreatePopup(elements.ToArray());

            _popupStack.Push(popupController);
            return popupController;
        }

        public PopupController<YesNoPopupModel> ShowYesNoPopup(YesNoPopupModel model)
        {
            PopupView popupView = Instantiate(popupPrefab, transform);
            PopupController<YesNoPopupModel> popupController = new(popupView, model);

            popupController.CreatePopup(
                new PopupHeader(model.HeaderText.Value),
                new PopupLabel(model.LabelText),
                new PopupButton("Cancel", () =>
                    {
                        Debug.Log($"{model.GetType()} Cancel clicked");
                        model.OnCancelClicked?.Invoke();
                    }
                    , new DMZState<bool>()),
                new PopupButton("Ok", () =>
                    {
                        Debug.Log($"{model.GetType()} Ok clicked");
                        model.OnOkClicked?.Invoke();
                    }
                    , new DMZState<bool>())
            );

            _popupStack.Push(popupController);
            return popupController;
        }

        public void OnDestroy()
        {
            foreach (var popup in _popupStack)
            {
                popup.Dispose();
            }

            _popupStack.Clear();
        }

        public void DisposePopup(IViewController controller)
        {
            RemoveFromStack(ref _popupStack, controller);
            controller.SetViewActive(false);
            controller.Dispose();
        }

        private static void RemoveFromStack<T>(ref Stack<T> stack, T item)
        {
            var tempList = new List<T>(stack);
            tempList.Remove(item);
            tempList.Reverse();
            stack.Clear();
            stack = new Stack<T>(tempList);
        }
    }
}