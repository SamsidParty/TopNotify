import { Button, Container, Divider } from "@chakra-ui/react";
import { useEffect, useState } from "react";
import {TbAlertTriangle, TbCurrencyDollar, TbInfoCircle, TbX} from "react-icons/tb";
import AutostartToggle from "./AutostartToggle";
import ClickThrough from "./ClickThrough";
import { DebugMenu } from "./DebugMenu";
import { useFirstRender } from "./Helper";
import MinimizeOnStartup from "./MinimizeOnStartup";
import MonitorSelect from "./MonitorSelect";
import ManageNotificationSounds from "./NotificationSounds";
import Preview from "./Preview";
import ReadAloud from "./ReadAloud";
import SoundInterceptionToggle from "./SoundInterceptionToggle";
import TestNotification from "./TestNotification";
import NotificationTransparency from "./Transparency";

window.Config = {
    Location: -1,
    Opacity: 0,
    ReadAloud: false,
    MinimizeOnStartup: true,
    AppReferences: []
};

// Called By C#, Sets The window.Config Object To The Saved Config File
window.SetConfig = async (config) => {
    Config = JSON.parse(config);
    window.setRerender(rerender + 1);
};

window.UploadConfig = () => {

    if (Config.Location == -1) {
        //Config Hasn't Loaded Yet
        return;
    }

    igniteView.commandBridge.WriteConfigFile(JSON.stringify(Config));
    window.setRerender(rerender + 1);
};

window.ChangeSwitch = function (key, e) {
    Config[key] = e.target.checked;
    UploadConfig();
    window.setRerender(rerender + 1);
};

window.ChangeValue = function (key, e) {
    Config[key] = e;
    UploadConfig();
    window.setRerender(rerender + 1);
};

function App() {

    let [rerender, setRerender] = useState(0);
    window.rerender = rerender;
    window.setRerender = setRerender;
    
    if (useFirstRender()) {
        igniteView.commandBridge.invoke("RequestConfig");
    }

    useFitWindowToContent();

    return (
        <div className={"app" + ((rerender > 0) ? " loaded" : "")}>

            <DebugMenu></DebugMenu>

            <div data-webview-drag className="draggableHeader">
                <img src="/Image/IconTiny.png"></img>
                <h2>TopNotify</h2>
            </div>

            <div className="windowCloseButton">
                <Button className="iconButton" onClick={() => window.close()}><TbX /></Button>
            </div>

            <TestNotification></TestNotification>

            <Preview></Preview>

            <MonitorSelect></MonitorSelect>

            {
                window.errorList?.map((error, i) => {
                    return (<ErrorMessage key={i} error={error}></ErrorMessage>);
                })
            }

            <Container>
                <ClickThrough></ClickThrough>
                <Divider />
                <NotificationTransparency></NotificationTransparency>
            </Container>

            <Container>
                <ReadAloud></ReadAloud>
                <Divider />
                <SoundInterceptionToggle></SoundInterceptionToggle>
                <Divider />
                <ManageNotificationSounds></ManageNotificationSounds>
            </Container>

            <Container>
                <AutostartToggle></AutostartToggle>
                <Divider />
                <MinimizeOnStartup></MinimizeOnStartup>
            </Container>

            <div className='aboutButtons'>
                <Button onClick={() => igniteView.commandBridge.About()}><TbInfoCircle/>About TopNotify</Button>
                <Button onClick={() => igniteView.commandBridge.Donate()}><TbCurrencyDollar/>Donate</Button>
            </div>
        </div>
    );
}

// Keeps The Window Height Equal To The Content Height (eg. After Loading, Changing The Display Or Showing An Error)
// The Backend Caps The Height To The Screen, .app Scrolls If The Content Is Still Taller
function useFitWindowToContent() {
    useEffect(() => {
        const app = document.querySelector(".app");
        if (!app || !window.ResizeObserver) { return; }

        let frame = 0;
        const fit = () => {
            cancelAnimationFrame(frame);
            frame = requestAnimationFrame(() => {
                if (!app.classList.contains("loaded")) { return; }

                // Bottom Edge Of The Lowest Element Inside .app (offsetTop Is Relative To .app, Which Is position: relative)
                let contentHeight = 0;
                for (const child of app.children) {
                    const marginBottom = parseFloat(getComputedStyle(child).marginBottom) || 0;
                    contentHeight = Math.max(contentHeight, child.offsetTop + child.offsetHeight + marginBottom);
                }

                // .app Is calc(100vh - 27px) High, So The Window Needs The Content Height Plus Those 27px
                const neededHeight = Math.ceil(contentHeight + 27);
                if (Math.abs(neededHeight - window.innerHeight) < 2) { return; }

                igniteView.commandBridge.FitWindowToContent(neededHeight, window.innerHeight, window.devicePixelRatio || 1);
            });
        };

        const observer = new ResizeObserver(fit);
        for (const child of app.children) { observer.observe(child); }
        fit();

        return () => {
            observer.disconnect();
            cancelAnimationFrame(frame);
        };
    });
}

function ErrorMessage(props) {
    return (
        <div className="errorMessage"><TbAlertTriangle/>{props.error.Text}</div>
    );
}


export default App;
