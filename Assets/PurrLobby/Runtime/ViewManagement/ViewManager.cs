using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace PurrLobby
{
    public class ViewManager : MonoBehaviour
    {
        [SerializeField] private List<View> allViews = new();
        [SerializeField] private View defaultView;
        [SerializeField] private bool showErrorsOnlyAfterLobbyAction;
        private bool _lobbyActionRequested;
        private LobbyManager _lobbyManager;
        private string _errorMessage;

        private void Awake()
        {
            _lobbyManager = FindFirstObjectByType<LobbyManager>();
            if (_lobbyManager)
                _lobbyManager.OnError.AddListener(OnLobbyError);
        }

        private void OnDestroy()
        {
            if (_lobbyManager)
                _lobbyManager.OnError.RemoveListener(OnLobbyError);
        }

        private void OnLobbyError(string message)
        {
            if (showErrorsOnlyAfterLobbyAction && !_lobbyActionRequested) return;
            ShowError(message);
        }

        public void ShowError(string message)
        {
            HideView<CreatingRoomView>();
            HideView<LoadingRoomView>();
            _errorMessage = message;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_errorMessage))
                return;

            var width = Mathf.Min(480f, Screen.width - 32f);
            GUILayout.BeginArea(new Rect((Screen.width - width) / 2f, Screen.height / 2f - 80f, width, 160f), GUI.skin.box);
            GUILayout.Label(_errorMessage, new GUIStyle(GUI.skin.label) { wordWrap = true });
            if (GUILayout.Button("OK"))
                _errorMessage = null;
            GUILayout.EndArea();
        }

        private void Start()
        {
            foreach (var view in allViews)
            {
                HideViewInternal(view);
            }
            ShowViewInternal(defaultView);
        }

        public void ShowView<T>(bool hideOthers = true) where T : View
        {
            foreach (var view in allViews)
            {
                if (!view)
                    continue;
                if (view.GetType() == typeof(T))
                {
                    ShowViewInternal(view);
                }
                else
                {
                    if(hideOthers)
                        HideViewInternal(view);
                }
            }
        }

        public void HideView<T>() where T : View
        {
            foreach (var view in allViews)
            {
                if(view.GetType() == typeof(T))
                    HideViewInternal(view);
            }
        }

        private void ShowViewInternal(View view)
        {
            view.canvasGroup.alpha = 1;
            view.canvasGroup.interactable = true;
            view.canvasGroup.blocksRaycasts = true;
            view.OnShow();
            view.OnViewShow?.Invoke();
        }

        private void HideViewInternal(View view)
        {
            if(!view)
                return;

            if (view.canvasGroup)
            {
                view.canvasGroup.alpha = 0;
                view.canvasGroup.interactable = false;
                view.canvasGroup.blocksRaycasts = false;
            }
            
            view.OnHide();
            view.OnViewHide?.Invoke();
        }

        #region Events

        public void OnRoomJoined()
        {
            ShowView<LobbyView>();
        }   
        
        public void OnRoomLeft()
        {
            ShowView<MainMenuView>();
        }

        public void OnBrowseClicked()
        {
            _lobbyActionRequested = true;
            ShowView<BrowseView>();
        }
        
        public void OnRoomCreateClicked()
        {
            _lobbyActionRequested = true;
            _errorMessage = null;
            ShowView<CreatingRoomView>(false);
        }
        
        public void OnJoiningRoom()
        {
            _lobbyActionRequested = true;
            ShowView<LoadingRoomView>(false);
        }

        public void OnLeaveBrowseClicked()
        {
            ShowView<MainMenuView>();
        }

        #endregion
    }
    
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class View : MonoBehaviour
    {
        private CanvasGroup _canvasGroup;
        public CanvasGroup canvasGroup => _canvasGroup;

        public UnityEvent OnViewShow = new();
        public UnityEvent OnViewHide = new();

        protected virtual void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
        }

        public virtual void OnShow() {}
        public virtual void OnHide() {}
    }
}
