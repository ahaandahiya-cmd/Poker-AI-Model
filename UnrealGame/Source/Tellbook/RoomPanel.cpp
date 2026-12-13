#include "Room.h"
#include "Misc/Paths.h"
#include "Styling/SlateTypes.h"
#include "Components/ButtonSlot.h"
#include "Blueprint/WidgetTree.h"
#include "Components/VerticalBox.h"
#include "Components/VerticalBoxSlot.h"
#include "Components/HorizontalBox.h"
#include "Components/HorizontalBoxSlot.h"
#include "Components/CanvasPanel.h"
#include "Components/CanvasPanelSlot.h"
#include "Components/Border.h"
#include "Components/TextBlock.h"
#include "Components/EditableTextBox.h"
#include "Components/Slider.h"
#include "Components/ScrollBox.h"
#include "GameFramework/GameUserSettings.h"
#include "Engine/Engine.h"
#include "Engine/World.h"
#include "TimerManager.h"
#include "Kismet/KismetSystemLibrary.h"

TSharedRef<SWidget> URoomPanel::RebuildWidget(){
    if(WidgetTree && !WidgetTree->RootWidget)WidgetTree->RootWidget=WidgetTree->ConstructWidget<UCanvasPanel>();
    return Super::RebuildWidget();
}
static void ApplyType(UTextBlock* Label,int32 Size,bool Strong=false){
    const FString File=FPaths::Combine(FPaths::ProjectContentDir(),TEXT("Type"),Strong?TEXT("GoogleSans-Bold.ttf"):TEXT("GoogleSans-Regular.ttf"));
    auto Font=Label->GetFont();
    if(FPaths::FileExists(File))Font=FSlateFontInfo(File,Size);
    Font.Size=Size;Label->SetFont(Font);
}
void URoomPanel::Line(const FString& S,int32 Size){
    auto* L=WidgetTree->ConstructWidget<UTextBlock>();L->SetText(FText::FromString(S));
    ApplyType(L,Size,Size>=19);L->SetAutoWrapText(true);
    Box->AddChildToVerticalBox(L)->SetPadding(FMargin(4,3));
}
void URoomPanel::Option(const FString& Title,const FString& Key,UPanelWidget* Parent){
    auto* B=WidgetTree->ConstructWidget<UTellbookButton>();B->Key=Key;
    B->Handler=[this](const FString& K){Mode->Input(K);};B->OnClicked.AddDynamic(B,&UTellbookButton::Press);
    B->SetBackgroundColor(Key.StartsWith("pick:") && Key.Mid(5)==Selected?FLinearColor(.84,.34,.28):FLinearColor(.14,.23,.25));
    auto* L=WidgetTree->ConstructWidget<UTextBlock>();L->SetText(FText::FromString(Title));ApplyType(L,15,true);L->SetJustification(ETextJustify::Center);
    B->SetContent(L);
    auto* buttonSlot=CastChecked<UButtonSlot>(L->Slot);
    buttonSlot->SetHorizontalAlignment(HAlign_Fill);
    buttonSlot->SetVerticalAlignment(VAlign_Center);
    buttonSlot->SetPadding(FMargin(10,7));
    if(auto* Row=Cast<UHorizontalBox>(Parent)){auto* slot=Row->AddChildToHorizontalBox(B);slot->SetPadding(4);slot->SetSize(FSlateChildSize(ESlateSizeRule::Fill));}
    else Box->AddChildToVerticalBox(B)->SetPadding(FMargin(4,3));
}
void URoomPanel::Slide(float V){Target=FMath::RoundToInt(FMath::Lerp(float(Min),float(Max),V));if(PriceLabel)PriceLabel->SetText(FText::FromString(FString::Printf(TEXT("Wager to %d pts"),Target)));}
void URoomPanel::Build(ARoomMode* R){
    Mode=R;auto* Canvas=Cast<UCanvasPanel>(WidgetTree->RootWidget);
    if(!Canvas){Canvas=WidgetTree->ConstructWidget<UCanvasPanel>();WidgetTree->RootWidget=Canvas;}else Canvas->ClearChildren();
    Names.Reset();Amount=nullptr;PriceLabel=nullptr;
    bool playing=R->Page=="Table" && R->State.IsValid() && R->State->HasField(TEXT("Actor"));
    bool curtain=playing && R->State->GetBoolField(TEXT("curtain"));
    auto* bg=WidgetTree->ConstructWidget<UBorder>();bg->SetPadding(FMargin(14,8));
    bg->SetBrushColor(FLinearColor(.021,.032,.044,curtain?1:.96));auto* slot=Canvas->AddChildToCanvas(bg);
    if(curtain){slot->SetAnchors(FAnchors(0,0,1,1));slot->SetOffsets(FMargin(0));}
    else if(playing){slot->SetAnchors(FAnchors(.04,.72,.96,.99));slot->SetOffsets(FMargin(0));}
    else {slot->SetAnchors(FAnchors(.04,.06,.49,.94));slot->SetOffsets(FMargin(0));}
    auto* scroll=WidgetTree->ConstructWidget<UScrollBox>();bg->SetContent(scroll);Box=WidgetTree->ConstructWidget<UVerticalBox>();scroll->AddChild(Box);
    if(!R->Message.IsEmpty())Line(R->Message);
    if(playing){
        auto s=R->State;int actor=s->GetNumberField(TEXT("Actor"));
        if(curtain){Line(TEXT("Pass to ")+s->GetArrayField(TEXT("seats"))[actor]->AsObject()->GetStringField(TEXT("Name")),28);Option("Ready — reveal cards","ready");return;}
        Line(FString::Printf(TEXT("Hand %d   ·   %s   ·   Pot %d pts   ·   Blinds 10 / 20"),(int)s->GetNumberField(TEXT("Number")),*s->GetStringField(TEXT("stage")),(int)s->GetNumberField(TEXT("pot"))),19);
        Line(s->GetStringField(TEXT("status")));
        auto* actions=WidgetTree->ConstructWidget<UHorizontalBox>();Box->AddChild(actions);
        for(auto& v:s->GetArrayField(TEXT("moves"))){auto m=v->AsString();Option(m=="Call"?FString::Printf(TEXT("Call %d"),(int)s->GetNumberField(TEXT("ToCall"))):m,"pick:"+m,actions);}
        if(Selected=="Bet" || Selected=="Raise"){
            Min=s->GetNumberField(TEXT("MinTo"));Max=s->GetNumberField(TEXT("MaxTo"));Target=FMath::Clamp(Target,Min,Max);
            auto* row=WidgetTree->ConstructWidget<UHorizontalBox>();Box->AddChild(row);Option("−","less",row);
            Amount=WidgetTree->ConstructWidget<USlider>();row->AddChildToHorizontalBox(Amount)->SetSize(FSlateChildSize(ESlateSizeRule::Fill));
            Amount->SetValue(Max==Min?0:float(Target-Min)/(Max-Min));Amount->OnValueChanged.AddDynamic(this,&URoomPanel::Slide);
            Option("+","more",row);PriceLabel=WidgetTree->ConstructWidget<UTextBlock>();row->AddChild(PriceLabel);Slide(Amount->GetValue());
        }
        auto* nav=WidgetTree->ConstructWidget<UHorizontalBox>();Box->AddChild(nav);
        if(!Selected.IsEmpty())Option("Confirm action","act",nav);
        if(s->GetBoolField(TEXT("canDeal")))Option("Next hand","next",nav);
        if(actor>0 && s->GetBoolField(TEXT("human")))Option("Hand seat to AI","leave",nav);
        Option(R->CloseView?"Standard camera":"Close-up","camera",nav);Option("Menu","home",nav);return;
    }
    Line(R->Page=="Home"?TEXT("Tellbook AI"):R->Page,30);
    if(R->Page=="Home"){
        if(!R->Message.IsEmpty())Option("Reload saved table","reload");
        Line("Texas Hold’em   ·   Virtual points only");
        if(R->State.IsValid() && R->State->HasField(TEXT("Id")))Option("Resume saved table","resume");
        Option("Play · Four seats","four");Option("Play vs AI","solo");Option("Local multiplayer","local");
        Option("Statistics","stats");Option("AI lab","lab");Option("Settings","settings");Option("Exit","exit");return;
    }
    if(R->Page=="Lobby"){
        Line(FString::Printf(TEXT("%d seats  ·  %d local players  ·  1,000 points each"),R->Players,R->Humans));
        if(R->Players==4){Option("Change number of local players","people");}
        for(int i=0;i<R->Humans;i++){auto* N=WidgetTree->ConstructWidget<UEditableTextBox>();N->SetText(FText::FromString(R->PlayerNames.IsValidIndex(i)?R->PlayerNames[i]:FString::Printf(TEXT("Player %d"),i+1)));Names.Add(N);Box->AddChildToVerticalBox(N)->SetPadding(4);}
        Option(FString::Printf(TEXT("AI difficulty: %s"),R->Difficulty==0?TEXT("Quick"):R->Difficulty==2?TEXT("Deep"):TEXT("Standard")),"difficulty");
        Option("Start game","new");
    }else if(R->Page=="Replace table"){Line("Replace the saved table with a fresh session? Lifetime statistics are kept.");Option("Start fresh","start");}
    else if(R->Page=="Settings"){
        auto* U=GEngine->GetGameUserSettings();Line(FString::Printf(TEXT("Quality %d   ·   Frame limit %.0f   ·   VSync %s"),U->GetOverallScalabilityLevel()+1,U->GetFrameRateLimit(),U->IsVSyncEnabled()?TEXT("on"):TEXT("off")));
        auto* row=WidgetTree->ConstructWidget<UHorizontalBox>();Box->AddChild(row);
        for(int i=0;i<4;i++)Option(TArray<FString>{"Low","Medium","High","Ultra"}[i],"quality"+FString::FromInt(i),row);
        Line("With all players' permission, remember their public actions on this PC for future matches.");
        Option(R->RememberOpponents?"Disable and erase opponent memory":"Enable local opponent memory","memoryToggle");
        Option("Toggle fullscreen","screen");Option("Cycle resolution","resolution");Option("Cycle frame limit","fps");Option("Toggle VSync","vsync");
    }else if(R->Page=="AI lab"){Line("Local equity sampling with balanced, conservative, aggressive and adaptive policies. Candidate evaluation runs separately from the table.");Option("Hand history","history");}
    else{if(R->Page=="Statistics")Line("Player   |   Human (1/0)   |   Hands   |   Wins   |   Net   |   Stack");for(const auto& L:R->Lines)Line(L);if(R->Lines.IsEmpty())Line("No completed hands yet.");}
    Option("Back to menu","home");
}
void ARoomMode::Input(const FString& K){
    if(Busy)return;
    if(Page=="Lobby"){PlayerNames.Reset();for(auto* N:Panel->Names)PlayerNames.Add(N->GetText().ToString());}
    if(K=="exit"){UKismetSystemLibrary::QuitGame(this,nullptr,EQuitPreference::Quit,false);return;}
    if(K=="home"){GetWorldTimerManager().ClearTimer(BotTimer);ClearPieces();Page="Home";Message.Empty();CloseView=false;Panel->Selected.Empty();}
    else if(K=="solo" || K=="four" || K=="local"){Page="Lobby";Players=K=="solo"?2:4;Humans=K=="local"?2:1;PlayerNames.Empty();}
    else if(K=="people")Humans=Humans%4+1;
    else if(K=="difficulty")Difficulty=(Difficulty+1)%3;
    else if(K=="new" && State.IsValid() && State->HasField(TEXT("Id")))Page="Replace table";
    else if(K=="new" || K=="start"){Send("start");return;}
    else if(K=="lab")Page="AI lab";
    else if(K=="settings"){Page="Settings";Send("memory");return;}
    else if(K=="memoryToggle"){Send(RememberOpponents?"forget":"remember");return;}
    else if(K=="stats" || K=="history"){Page=K=="stats"?"Statistics":"Hand history";Send(K);return;}
    else if(K=="reload"){Send("view");return;}
    else if(K=="resume"){Page="Table";Send("view");return;}
    else if(K=="ready" || K=="act" || K=="leave" || K=="next"){Cover();Send(K);return;}
    else if(K=="camera")CloseView=!CloseView;
    else if(K.StartsWith("pick:")){Panel->Selected=K.Mid(5);Panel->Target=State->GetNumberField(TEXT("MinTo"));}
    else if(K=="more" || K=="less")Panel->Target=FMath::Clamp(Panel->Target+(K=="more"?1:-1),Panel->Min,Panel->Max);
    else if(Page=="Settings"){
        auto* U=GEngine->GetGameUserSettings();
        if(K.StartsWith("quality"))U->SetOverallScalabilityLevel(FCString::Atoi(*K.Right(1)));
        if(K=="screen")U->SetFullscreenMode(U->GetFullscreenMode()==EWindowMode::Windowed?EWindowMode::WindowedFullscreen:EWindowMode::Windowed);
        if(K=="vsync")U->SetVSyncEnabled(!U->IsVSyncEnabled());
        if(K=="resolution")U->SetScreenResolution(U->GetScreenResolution().X>=1920?FIntPoint(1280,720):FIntPoint(1920,1080));
        if(K=="fps"){float F=U->GetFrameRateLimit();U->SetFrameRateLimit(F==30?60:F==60?120:30);}
        U->ApplySettings(false);
    }
    Panel->Build(this);
}