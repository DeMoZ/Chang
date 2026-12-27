using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Chang.Tests.EditMode
{
    public class LoginViewStatusTests
    {
        private const string PrefabPath = "Assets/Project/UI/Views/LoginView.prefab";

        private GameObject _instance;
        private Component _view;
        private Assembly _loginAssembly;
        private Type _modelType;
        private Type _stateType;
        private Type _responseType;
        private object _model;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            _instance = Object.Instantiate(prefab);
            _view = _instance.GetComponents<MonoBehaviour>().Single(c => c != null && c.GetType().Name == "LogInView");
            _loginAssembly = _view.GetType().Assembly;
            _modelType = _loginAssembly.GetType("DMZ.Legacy.LoginScreen.LogInModel", true);
            _stateType = _loginAssembly.GetType("DMZ.Legacy.LoginScreen.LoginViewState", true);
            _responseType = _loginAssembly.GetType("DMZ.Legacy.LoginScreen.ResponseType", true);
            _model = Activator.CreateInstance(_modelType);
        }

        [TearDown]
        public void TearDown()
        {
            if (_instance != null)
            {
                Object.DestroyImmediate(_instance);
            }
        }

        private void InitView(Delegate formatter)
        {
            var initMethod = _view.GetType().GetMethod("Init", BindingFlags.Public | BindingFlags.Instance);
            Assert.IsNotNull(initMethod);
            initMethod.Invoke(_view, new object[] { _model, formatter });
        }

        private Delegate CreateFormatter(Func<string, string> formatByName)
        {
            var funcType = typeof(Func<,>).MakeGenericType(_responseType, typeof(string));
            var helperMethod = typeof(LoginViewStatusTests).GetMethod(nameof(InvokeFormatter), BindingFlags.NonPublic | BindingFlags.Static);
            _activeFormatByName = formatByName;
            var typedMethod = helperMethod.MakeGenericMethod(_responseType);
            return Delegate.CreateDelegate(funcType, typedMethod);
        }

        private static Func<string, string> _activeFormatByName;

        private static string InvokeFormatter<TEnum>(TEnum value)
        {
            return _activeFormatByName(value.ToString());
        }

        private void SetState(string stateName)
        {
            var state = Enum.Parse(_stateType, stateName);
            _modelType.GetProperty("CurrentLoginViewState", BindingFlags.Public | BindingFlags.Instance).SetValue(_model, state);
        }

        private void SetGuest(bool isGuest)
        {
            var action = (Action<bool>)_modelType.GetField("OnGuestChanged", BindingFlags.Public | BindingFlags.Instance).GetValue(_model);
            action?.Invoke(isGuest);
        }

        private void RaiseRespond(string responseName)
        {
            var response = Enum.Parse(_responseType, responseName);
            var action = (Delegate)_modelType.GetField("OnLoginRespond", BindingFlags.Public | BindingFlags.Instance).GetValue(_model);
            action?.DynamicInvoke(response);
        }

        private T Field<T>(string name) where T : Object
        {
            var property = new SerializedObject(_view).FindProperty(name);
            Assert.IsNotNull(property, name);
            return property.objectReferenceValue as T;
        }

        [Test]
        public void NamedAccountDeleteFailure_ShowsFormattedErrorOnConfirmOnly()
        {
            InitView(CreateFormatter(name => $"fmt:{name}"));
            SetState("Signed");
            SetGuest(false);

            Field<Button>("_deleteBtn").onClick.Invoke();
            RaiseRespond("DeleteFailed");

            var confirm = Field<GameObject>("_confirmContent");
            var confirmStatus = Field<TMP_Text>("_confirmStatusLbl");
            var guestStatus = Field<TMP_Text>("_guestStatusLbl");

            Assert.IsTrue(confirm.activeSelf);
            Assert.IsTrue(confirmStatus.gameObject.activeSelf);
            Assert.AreEqual("fmt:DeleteFailed", confirmStatus.text);
            Assert.IsFalse(guestStatus.gameObject.activeSelf);
            Assert.IsEmpty(guestStatus.text);
        }

        [Test]
        public void GuestDeleteFailure_ShowsOnConfirmAndDoesNotLeakToGuestCard()
        {
            InitView(CreateFormatter(name => $"fmt:{name}"));
            SetState("Signed");
            SetGuest(true);

            Field<Button>("_deleteBtn").onClick.Invoke();
            RaiseRespond("DeleteFailed");

            var confirmStatus = Field<TMP_Text>("_confirmStatusLbl");
            var guestStatus = Field<TMP_Text>("_guestStatusLbl");

            Assert.IsTrue(confirmStatus.gameObject.activeSelf);
            Assert.AreEqual("fmt:DeleteFailed", confirmStatus.text);
            Assert.IsFalse(guestStatus.gameObject.activeSelf);
            Assert.IsEmpty(guestStatus.text);

            Field<Button>("_notSureBtn").onClick.Invoke();

            Assert.IsFalse(confirmStatus.gameObject.activeSelf);
            Assert.IsEmpty(confirmStatus.text);
            Assert.IsFalse(guestStatus.gameObject.activeSelf);
            Assert.IsEmpty(guestStatus.text);
        }

        [Test]
        public void DeleteRetry_ClearsConfirmStatusAndInvokesOnDeleteClick()
        {
            InitView(CreateFormatter(name => $"fmt:{name}"));
            SetState("Signed");
            SetGuest(false);

            var deleteInvoked = false;
            _modelType.GetField("OnDeleteClick", BindingFlags.Public | BindingFlags.Instance).SetValue(_model, (Action)(() => deleteInvoked = true));

            Field<Button>("_deleteBtn").onClick.Invoke();
            RaiseRespond("DeleteFailed");

            var confirmStatus = Field<TMP_Text>("_confirmStatusLbl");
            Assert.IsTrue(confirmStatus.gameObject.activeSelf);

            Field<Button>("_sureBtn").onClick.Invoke();

            Assert.IsTrue(deleteInvoked);
            Assert.IsFalse(confirmStatus.gameObject.activeSelf);
            Assert.IsEmpty(confirmStatus.text);
        }

        [Test]
        public void BackFromConfirm_ClearsBothStatusesAndReopenStartsClean()
        {
            InitView(CreateFormatter(name => $"fmt:{name}"));
            SetState("Signed");
            SetGuest(true);

            Field<Button>("_deleteBtn").onClick.Invoke();
            RaiseRespond("DeleteFailed");
            Field<Button>("_notSureBtn").onClick.Invoke();

            var confirm = Field<GameObject>("_confirmContent");
            var confirmStatus = Field<TMP_Text>("_confirmStatusLbl");
            var guestStatus = Field<TMP_Text>("_guestStatusLbl");

            Assert.IsFalse(confirm.activeSelf);
            Assert.IsEmpty(confirmStatus.text);
            Assert.IsFalse(confirmStatus.gameObject.activeSelf);
            Assert.IsEmpty(guestStatus.text);
            Assert.IsFalse(guestStatus.gameObject.activeSelf);

            Field<Button>("_deleteBtn").onClick.Invoke();

            Assert.IsTrue(confirm.activeSelf);
            Assert.IsEmpty(confirmStatus.text);
            Assert.IsFalse(confirmStatus.gameObject.activeSelf);
        }

        [Test]
        public void GuestProviderFailure_ShowsOnGuestCardAndOpeningConfirmClearsIt()
        {
            InitView(CreateFormatter(name => $"fmt:{name}"));
            SetState("Signed");
            SetGuest(true);

            RaiseRespond("Error");

            var confirmStatus = Field<TMP_Text>("_confirmStatusLbl");
            var guestStatus = Field<TMP_Text>("_guestStatusLbl");

            Assert.IsTrue(guestStatus.gameObject.activeSelf);
            Assert.AreEqual("fmt:Error", guestStatus.text);
            Assert.IsFalse(confirmStatus.gameObject.activeSelf);

            Field<Button>("_deleteBtn").onClick.Invoke();

            Assert.IsFalse(guestStatus.gameObject.activeSelf);
            Assert.IsEmpty(guestStatus.text);
            Assert.IsFalse(confirmStatus.gameObject.activeSelf);
        }

        [Test]
        public void NullFormatter_UsesReadableEnglishDefaults()
        {
            InitView(null);
            SetState("Signed");
            SetGuest(false);

            Field<Button>("_deleteBtn").onClick.Invoke();
            RaiseRespond("DeleteFailed");

            var confirmStatus = Field<TMP_Text>("_confirmStatusLbl");
            Assert.IsTrue(confirmStatus.gameObject.activeSelf);
            Assert.IsNotEmpty(confirmStatus.text);
            Assert.AreNotEqual("Some Error", confirmStatus.text);

            RaiseRespond("Error");
            Assert.IsTrue(confirmStatus.gameObject.activeSelf);
            Assert.IsNotEmpty(confirmStatus.text);
            Assert.AreNotEqual("Some Error", confirmStatus.text);
        }

        [Test]
        public void NonSignedStates_RouteStatusToStateLabelOnly()
        {
            InitView(CreateFormatter(name => $"fmt:{name}"));

            var selectStatus = Field<TMP_Text>("_selectStatusLbl");
            var formStatus = Field<TMP_Text>("_statusLbl");
            var confirmStatus = Field<TMP_Text>("_confirmStatusLbl");
            var guestStatus = Field<TMP_Text>("_guestStatusLbl");

            SetState("SelectLoginType");
            RaiseRespond("Error");
            Assert.IsTrue(selectStatus.gameObject.activeSelf);
            Assert.AreEqual("fmt:Error", selectStatus.text);
            Assert.IsFalse(confirmStatus.gameObject.activeSelf);
            Assert.IsFalse(guestStatus.gameObject.activeSelf);

            SetState("LogIn");
            RaiseRespond("InvalidPassword");
            Assert.AreEqual("fmt:InvalidPassword", formStatus.text);
            Assert.IsFalse(selectStatus.gameObject.activeSelf);
            Assert.IsFalse(confirmStatus.gameObject.activeSelf);
            Assert.IsFalse(guestStatus.gameObject.activeSelf);

            SetState("SignUp");
            RaiseRespond("ExistsAlready");
            Assert.AreEqual("fmt:ExistsAlready", formStatus.text);
            Assert.IsFalse(selectStatus.gameObject.activeSelf);
            Assert.IsFalse(confirmStatus.gameObject.activeSelf);
            Assert.IsFalse(guestStatus.gameObject.activeSelf);
        }
    }
}
