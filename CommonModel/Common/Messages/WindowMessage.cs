using CommonModel.Common.Enums;

namespace CommonModel.Common.Messages
{
    public class WindowMessage<T>
    {
        public  T ? message { get;  }
        public WindowEventType action  { get;  }
        public WindowMessage(T message, WindowEventType action)
        {
            this.message = message;
            this.action = action;
        }
        public WindowMessage(WindowEventType action) => this.action = action;
                
    }
}
