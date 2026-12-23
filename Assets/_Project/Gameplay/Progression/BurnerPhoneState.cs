using System.Collections.Generic;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Progression
{
    public sealed class BurnerPhoneMessage
    {
        public string Sender;
        public string MessageKey;
        public bool IsRead;
    }

    public sealed class BurnerPhoneState
    {
        private readonly List<BurnerPhoneMessage> _messages = new List<BurnerPhoneMessage>();

        public bool IsOpen { get; private set; }
        public PhoneAppTab ActiveTab { get; private set; } = PhoneAppTab.Messages;
        public IReadOnlyList<BurnerPhoneMessage> Messages => _messages;

        public int UnreadCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _messages.Count; i++)
                {
                    if (!_messages[i].IsRead) count++;
                }
                return count;
            }
        }

        public bool TryOpen(bool isValetDriving, bool isCleaning)
        {
            if (isValetDriving || isCleaning) return false;
            IsOpen = true;
            SelectTab(PhoneAppTab.Messages);
            return true;
        }

        public bool TryOpen(bool blocked)
        {
            return TryOpen(blocked, false);
        }

        public void Close()
        {
            IsOpen = false;
        }

        public void SelectTab(PhoneAppTab tab)
        {
            ActiveTab = tab;
            if (tab == PhoneAppTab.Messages) MarkMessagesRead();
        }

        public void MarkMessagesRead()
        {
            for (int i = 0; i < _messages.Count; i++)
            {
                _messages[i].IsRead = true;
            }
        }

        public void ReceiveMessage(string sender, string messageKey)
        {
            _messages.Add(new BurnerPhoneMessage
            {
                Sender = sender ?? string.Empty,
                MessageKey = messageKey ?? string.Empty,
                IsRead = false
            });
        }

        public void ClearMessages()
        {
            _messages.Clear();
        }
    }
}
